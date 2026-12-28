import {ref, type Ref, inject, computed, watch, onScopeDispose} from 'vue'
import {defineStore} from 'pinia'
import {
    TimeTrackClient,
    TimeTrackingDay,
    TimeTrackingDayType, 
    TimeTrackingEntryType,
    TimeTrackingWeek,
    TimeTrackingYearRange,
    UpdateDay_Request
} from "@/services/time-track-client.generated";
import {clampWeek, clampYear, type YearAndWeek} from "@/util/week-navigation-util";
import {useTopicStore} from "@/stores/topic-store";
import {UiTimeTrackingWeek} from "@/stores/models/ui-time-tracking-week";
import {UiTimeTrackingDay} from "@/stores/models/ui-time-tracking-day";
import {UiTimeTrackingEntry} from "@/stores/models/ui-time-tracking-entry";
import {useToast} from 'primevue/usetoast';

export const UPDATE_DEBOUNCE_MILLISECONDS = 1000;
export const UPDATE_MAX_WAIT_MILLISECONDS = 5000;

export const useTimeTrackingStore = defineStore('timeTrackingStore', () =>{
    const timeTrackClient = inject<TimeTrackClient>("TimeTrackClient")!;
    
    const topicStore = useTopicStore();
    const toast = useToast();

    let lastWeekFetchId = 0;
    let yearRangePromise: Promise<TimeTrackingYearRange> | null = null;
    const maxWeekNumberPromises = new Map<number, Promise<number>>();
    
    // State for throttled updates to the backend
    let pendingSnapshot: TimeTrackingDay | null = null;
    let debounceTimer: ReturnType<typeof setTimeout> | null = null;
    let maxWaitTimer: ReturnType<typeof setTimeout> | null = null;
    let updateChain: Promise<void> = Promise.resolve();
    let unfinishedUpdateCount = 0; // Updates queued or currently being sent
    let queuedUpdateCount = 0; // Updates waiting for another update to finish
    
    const currentWeek: Ref<UiTimeTrackingWeek | null> = ref(null);
    const selectedDay: Ref<UiTimeTrackingDay | null> = ref(null);
    const selectedEntry: Ref<UiTimeTrackingEntry | null> = ref(null);
    const isLoading: Ref<boolean> = ref(false);
    const dayTypeValues = ref([
        TimeTrackingDayType.CompensatoryTimeOff,
        TimeTrackingDayType.Holiday,
        TimeTrackingDayType.Ill,
        TimeTrackingDayType.OwnEducation,
        TimeTrackingDayType.PublicHoliday,
        TimeTrackingDayType.Training,
        TimeTrackingDayType.TrainingPreparation,
        TimeTrackingDayType.Weekend,
        TimeTrackingDayType.WorkingDay
    ]);
    const entryTypeValues = ref([
        TimeTrackingEntryType.Default,
        TimeTrackingEntryType.Training,
        TimeTrackingEntryType.OnCall
    ])
    
    const availableTopicCategories = computed(() =>{
        if(!selectedDay.value){ return []; }

        var selectedDayDate = new Date(selectedDay.value.date);
        
        return topicStore.getTopicsVisibleAt(selectedDayDate)
           .map(x => x.category)
           .filter(onlyUnique);
    });
    
    const availableTopicNames = computed(() =>{
        if(!selectedEntry.value){ return []; }
        if(!selectedEntry.value.topicCategory){ return []; }
        if(!selectedDay.value){ return []; }
        
        var selectedDayDate = new Date(selectedDay.value.date);
        
        const filterCategory = selectedEntry.value.topicCategory;
        return topicStore.getTopicsVisibleAt(selectedDayDate)
            .filter(x => x.category === filterCategory)
            .map(x => x.name)
            .filter(onlyUnique);
    })

    const canCurrentTopicBeInvoiced = computed(() => {
        if(!selectedEntry.value){ return false; }
        if(!selectedEntry.value?.topicName){ return false; }

        const topic = topicStore.topics.find(x =>
            x.category == selectedEntry.value!.topicCategory &&
            x.name == selectedEntry.value!.topicName);

        // noinspection RedundantIfStatementJS
        if(!topic || !topic.canBeInvoiced){ return false; }
        return true;
    });
    
    watch(
        canCurrentTopicBeInvoiced,
        (newValue) => {
            if(!selectedEntry.value){ return; }
            if(!newValue){
                selectedEntry.value.effortBilled = 0;
            }
        });
    
    // Save changes throttled (see flushPendingUpdate)
    watch(
        selectedDay,
        (newValue, oldValue) =>{
            if(!oldValue){ return; }
            if(newValue !== oldValue){ return; } // <-- We don't want to react, when user is just selecting another day
            if(!isDayValid(oldValue)){ return; }
            
            scheduleUpdate(oldValue);
        }, {
            deep: true
        });

    // Try to ensure debounced updates are sent when page closes / changes
    window.addEventListener('pagehide', onPageHide);
    window.addEventListener('beforeunload', onBeforeUnload);
    document.addEventListener('visibilitychange', onVisibilityChange);
    onScopeDispose(() => {
        window.removeEventListener('pagehide', onPageHide);
        window.removeEventListener('beforeunload', onBeforeUnload);
        document.removeEventListener('visibilitychange', onVisibilityChange);
        clearUpdateTimers();
    });
    
    /**
     * Schedules an update of the given day. The update is sent UPDATE_DEBOUNCE_MILLISECONDS after the last change,
     * but at most UPDATE_MAX_WAIT_MILLISECONDS after the first change of the current burst of changes.
     */
    function scheduleUpdate(day: UiTimeTrackingDay){
        // A pending change of another day must not be replaced by this one -> send it first
        if(pendingSnapshot && pendingSnapshot.date !== day.date){
            void flushPendingUpdate();
        }
        
        // Take a snapshot, so later changes on the UI object can't corrupt a queued update
        pendingSnapshot = day.toBackendModel();
        
        // Start of a new burst of changes -> start max wait timer
        if(!maxWaitTimer){
            maxWaitTimer = setTimeout(
                () => { void flushPendingUpdate(); },
                UPDATE_MAX_WAIT_MILLISECONDS);
        }
        
        // Restart debounce timer
        if(debounceTimer){ clearTimeout(debounceTimer); }
        debounceTimer = setTimeout(
            () => { void flushPendingUpdate(); },
            UPDATE_DEBOUNCE_MILLISECONDS);
    }
    
    /**
     * Sends a pending update to the backend immediately. Updates are serialized, so the backend
     * always ends up with the latest state. The returned promise resolves after the update is sent
     * (and all updates queued before). It never rejects.
     */
    function flushPendingUpdate(): Promise<void>{
        clearUpdateTimers();
        
        const snapshot = pendingSnapshot;
        if(!snapshot){ return updateChain; }
        pendingSnapshot = null;
        
        unfinishedUpdateCount++;
        if(unfinishedUpdateCount === 1){
            // No other update running -> start the request synchronously
            // (important on page unload, where queued promise callbacks won't run anymore)
            updateChain = sendUpdate(snapshot);
        } else {
            queuedUpdateCount++;
            updateChain = updateChain.then(() => {
                queuedUpdateCount--;
                return sendUpdate(snapshot);
            });
        }
        return updateChain;
    }
    
    /**
     * True, if there is a pending update or an update is currently being sent to the backend.
     */
    function hasUnsavedChanges(): boolean{
        return !!pendingSnapshot || unfinishedUpdateCount > 0;
    }
    
    async function sendUpdate(snapshot: TimeTrackingDay): Promise<void>{
        try{
            await timeTrackClient.updateDay(new UpdateDay_Request(snapshot));
        } catch {
            toast.add({
                severity: 'error',
                summary: 'Communication Error',
                detail: 'Unable to send data to backend!',
                life: 3000
            });
        } finally {
            unfinishedUpdateCount--;
        }
    }
    
    function clearUpdateTimers(){
        if(debounceTimer){
            clearTimeout(debounceTimer);
            debounceTimer = null;
        }
        if(maxWaitTimer){
            clearTimeout(maxWaitTimer);
            maxWaitTimer = null;
        }
    }
    
    // Flush pending updates when the user leaves / closes the page
    function onPageHide(){
        void flushPendingUpdate();
    }
    function onBeforeUnload(event: BeforeUnloadEvent){
        void flushPendingUpdate();
        
        // Requests already started are completed by the browser (keepalive). Only updates queued
        // behind another one can't be sent anymore -> let the user confirm leaving the page
        if(queuedUpdateCount > 0){
            event.preventDefault();
        }
    }
    function onVisibilityChange(){
        if(document.visibilityState === 'hidden'){ void flushPendingUpdate(); }
    }
    
    function isDayValid(day: UiTimeTrackingDay): Boolean{
        if(!day){ return false; }
        if(!day.date){ return false; }
        if(!day.type){ return false; }
        if(!day.entries){ return false; }
        
        for(let loop=0; loop<day.entries.length; loop++){
            var entry = day.entries[loop];
            if(!entry){ continue; }

            if(entry.effortInHours < 0){ return false; }
            if(entry.effortBilled < 0){ return false; }
        }
        
        return true;
    }
    
    function selectedEntryCategoryChanged(){
        if(!selectedEntry.value){ return; }
        selectedEntry.value.topicName = "";
    }
    
    function selectMonday(){
        void flushPendingUpdate();
        selectedDay.value = currentWeek.value?.monday ?? null;
        selectedEntry.value = null;
    }

    function selectTuesday(){
        void flushPendingUpdate();
        selectedDay.value = currentWeek.value?.tuesday ?? null;
        selectedEntry.value = null;
    }

    function selectWednesday(){
        void flushPendingUpdate();
        selectedDay.value = currentWeek.value?.wednesday ?? null;
        selectedEntry.value = null;
    }

    function selectThursday(){
        void flushPendingUpdate();
        selectedDay.value = currentWeek.value?.thursday ?? null;
        selectedEntry.value = null;
    }

    function selectFriday(){
        void flushPendingUpdate();
        selectedDay.value = currentWeek.value?.friday ?? null;
        selectedEntry.value = null;
    }

    function selectSaturday(){
        void flushPendingUpdate();
        selectedDay.value = currentWeek.value?.saturday ?? null;
        selectedEntry.value = null;
    }

    function selectSunday(){
        void flushPendingUpdate();
        selectedDay.value = currentWeek.value?.sunday ?? null;
        selectedEntry.value = null;
    }
    
    async function fetchCurrentWeek(): Promise<void> {
        await wrapWeekFetchCall(
            () => timeTrackClient.getCurrentWeek(),
            () => new Date().getDay());
    }
    
    async function fetchWeek(year: number, week: number): Promise<void> {
        const selectedDayOfWeek = currentWeek.value ? tryGetSelectedDayOfWeek() : new Date().getDay();
        await wrapWeekFetchCall(
            () => timeTrackClient.getWeek(year, week),
            () => selectedDayOfWeek);
    }
    
    function tryGetSelectedDayOfWeek(): number{
        if(!currentWeek.value){ return -1; }
        if(!selectedDay.value){ return -1; }

        const dateMilliseconds = Date.parse(selectedDay.value.date);
        const date = new Date(dateMilliseconds);
        return date.getDay();
    }
    
    function trySelectDayByDayOfWeek(dayOfWeek: number): boolean{
        if(!currentWeek.value){ return false; }
        
        switch (dayOfWeek){
            case 0: selectedDay.value = currentWeek.value.sunday; return true;
            case 1: selectedDay.value = currentWeek.value.monday; return true;
            case 2: selectedDay.value = currentWeek.value.tuesday; return true;
            case 3: selectedDay.value = currentWeek.value.wednesday; return true;
            case 4: selectedDay.value = currentWeek.value.thursday; return true;
            case 5: selectedDay.value = currentWeek.value.friday; return true;
            case 6: selectedDay.value = currentWeek.value.saturday; return true;
            default: selectedDay.value = currentWeek.value.monday; return false;
        }
    }
    
    function fetchYearRange(): Promise<TimeTrackingYearRange> {
        if(!yearRangePromise){
            yearRangePromise = timeTrackClient.getYearRange()
                .catch((error) => {
                    yearRangePromise = null;
                    throw error;
                });
        }
        return yearRangePromise;
    }

    /**
     * Fetches the number of the last calendar week in the given year from the backend (cached for the session).
     */
    function fetchMaxWeekNumber(year: number): Promise<number> {
        let result = maxWeekNumberPromises.get(year);
        if(!result){
            result = timeTrackClient.getYearMetadata(year)
                .then(x => x.maxWeekNumber)
                .catch((error) => {
                    maxWeekNumberPromises.delete(year);
                    throw error;
                });
            maxWeekNumberPromises.set(year, result);
        }
        return result;
    }

    /**
     * Clamps the given year and week into the valid range.
     * The year is clamped first, then the week is clamped to the weeks of that year.
     */
    async function resolveValidWeek(year: number, week: number): Promise<YearAndWeek> {
        const yearRange = await fetchYearRange();
        const validYear = clampYear(year, yearRange.minYear, yearRange.maxYear);
        const maxWeekNumber = await fetchMaxWeekNumber(validYear);
        return {
            year: validYear,
            week: clampWeek(week, maxWeekNumber)
        };
    }

    /**
     * Gets the week before the current week.
     * Returns null if there is no current week or the week before is out of the valid range.
     */
    async function getWeekBeforeThisWeek(): Promise<YearAndWeek | null> {
        if(!currentWeek.value){ return null; }

        const year = currentWeek.value.year;
        const weekNumber = currentWeek.value.weekNumber;
        
        let target: YearAndWeek;
        if(weekNumber > 1){
            target = { year: year, week: weekNumber - 1 };
        }else{
            const yearRange = await fetchYearRange();
            if(year - 1 < yearRange.minYear){ return null; }
            target = { year: year - 1, week: await fetchMaxWeekNumber(year - 1) };
        }
        return target;
    }

    /**
     * Gets the week after the current week.
     * Returns null if there is no current week or the week after is out of the valid range.
     */
    async function getWeekAfterThisWeek(): Promise<YearAndWeek | null> {
        if(!currentWeek.value){ return null; }

        const year = currentWeek.value.year;
        const weekNumber = currentWeek.value.weekNumber;

        let target: YearAndWeek;
        if(weekNumber < 52){
            target = { year: year, week: weekNumber + 1 };
        } else if(weekNumber === 52 && (await fetchMaxWeekNumber(year)) === 53){
            target = { year: year, week: 53 };
        } else {
            target = { year: year + 1, week: 1 };
        }
        
        if(target.year !== year){
            const yearRange = await fetchYearRange();
            if(target.year > yearRange.maxYear){ return null; }
        }
        return target;
    }

    function addNewEntry(){
        if(isLoading.value){ return; }
        if(!selectedDay.value){ return; }
        if(!selectedDay.value.entries){ return; }

        const newEntry = new UiTimeTrackingEntry(
            undefined,
            "",
            "",
            0,
            0,
            1,
            TimeTrackingEntryType.Default,
            "",
        );
        
        selectedDay.value.entries.push(newEntry);
        selectedEntry.value = newEntry;
    }
    
    function applyNewEntryCollection(entries : UiTimeTrackingEntry[]){
        if(isLoading.value){ return; }
        if(!selectedDay.value){ return; }
        
        selectedDay.value.entries = entries;
    }
    
    function copySelectedEntry(){
        if(isLoading.value){ return; }
        if(!selectedEntry.value){ return; }
        if(!selectedDay.value){ return; }
        if(!selectedDay.value.entries){ return; }

        const newEntry = new UiTimeTrackingEntry(
            undefined,
            selectedEntry.value.topicCategory,
            selectedEntry.value.topicName,
            selectedEntry.value.effortInHours,
            selectedEntry.value.effortBilled,
            selectedEntry.value.billingMultiplier,
            selectedEntry.value.type,
            selectedEntry.value.description,
        );

        selectedDay.value.entries.push(newEntry);
        selectedEntry.value = newEntry;
    }
    
    function deleteSelectedEntry(){
        if(isLoading.value){ return; }
        if(!selectedDay.value){ return; }
        if(!selectedEntry.value){ return; }
        if(!selectedDay.value.entries){ return; }

        const index = selectedDay.value.entries.indexOf(selectedEntry.value);
        if(index < 0){ return; }

        selectedDay.value.entries.splice(index, 1);
        
        if(selectedDay.value.entries.length > index){
            selectedEntry.value = selectedDay.value.entries[index] ?? null;
        } else if(selectedDay.value.entries.length > 0){
            selectedEntry.value = selectedDay.value.entries[index -1] ?? null;
        } else {
            selectedEntry.value = null;
        }
    }
    
    function copyEffortToEffortBilled(){
        if(isLoading.value){ return; }
        if(!selectedDay.value){ return; }
        if(!selectedEntry.value){ return; }
        if(!canCurrentTopicBeInvoiced.value){ return; }
        
        selectedEntry.value.effortBilled = selectedEntry.value.effortInHours;
    }
    
    /**
     * Private helper function for fetching a week from the backend. If multiple fetches overlap, only the result
     * of the latest one is applied (e.g. when the user navigates fast through the browser history).
     */
    async function wrapWeekFetchCall(
        fetchWeekFunction: () => Promise<TimeTrackingWeek>,
        getDayOfWeekToSelect: () => number){
        const weekFetchId = ++lastWeekFetchId;
        isLoading.value = true;
        try{
            // Send pending changes first, so the backend returns the latest state
            await flushPendingUpdate();
            
            const fetchedWeek = await fetchWeekFunction();
            if(weekFetchId !== lastWeekFetchId){ return; }
            
            currentWeek.value = UiTimeTrackingWeek.fromBackendModel(fetchedWeek);
            if(!trySelectDayByDayOfWeek(getDayOfWeekToSelect())){
                selectedDay.value = currentWeek.value.monday;
            }
            selectedEntry.value = null;
        }finally {
            if(weekFetchId === lastWeekFetchId){
                isLoading.value = false;
            }
        }
    }

    /**
     * Helper method for getting distinct entries of an array
     */
    function onlyUnique<T>(value: T, index: number, array: T[]) {
        return array.indexOf(value) === index;
    }
    
    return{
        currentWeek, 
        selectedDay, selectedEntry, isLoading,
        dayTypeValues, entryTypeValues,
        selectMonday, selectTuesday, selectWednesday, selectThursday, selectFriday, selectSaturday, selectSunday,
        fetchCurrentWeek, fetchWeek, resolveValidWeek, getWeekBeforeThisWeek, getWeekAfterThisWeek,
        availableTopicCategories, availableTopicNames, canCurrentTopicBeInvoiced,selectedEntryCategoryChanged,
        addNewEntry, copySelectedEntry, deleteSelectedEntry, copyEffortToEffortBilled,
        applyNewEntryCollection,
        flushPendingUpdate, hasUnsavedChanges
    }
});