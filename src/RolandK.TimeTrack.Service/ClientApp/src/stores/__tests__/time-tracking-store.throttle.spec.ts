import {describe, it, expect, vi, beforeEach, afterEach} from 'vitest'
import {createApp, nextTick} from 'vue'
import {createPinia, setActivePinia} from 'pinia'
import {
    TimeTrackingDay,
    TimeTrackingDayType,
    TimeTrackingWeek,
    UpdateDay_Request
} from '@/services/time-track-client.generated'

const toastAdd = vi.fn();
vi.mock('primevue/usetoast', () => ({
    useToast: () => ({ add: toastAdd })
}));

import {useTimeTrackingStore} from '@/stores/time-tracking-store'

type Deferred = { resolve: () => void, reject: (error: unknown) => void };

function createWeek(): TimeTrackingWeek {
    const createDay = (date: string) => new TimeTrackingDay({
        date: date,
        type: TimeTrackingDayType.WorkingDay,
        entries: []
    });
    return new TimeTrackingWeek({
        year: 2024,
        weekNumber: 51,
        monday: createDay('2024-12-16'),
        tuesday: createDay('2024-12-17'),
        wednesday: createDay('2024-12-18'),
        thursday: createDay('2024-12-19'),
        friday: createDay('2024-12-20'),
        saturday: createDay('2024-12-21'),
        sunday: createDay('2024-12-22')
    });
}

describe('time-tracking-store throttled updates', () => {
    let updateDay: ReturnType<typeof vi.fn>;
    let getWeek: ReturnType<typeof vi.fn>;
    let store: ReturnType<typeof useTimeTrackingStore>;

    beforeEach(async () => {
        vi.useFakeTimers();
        toastAdd.mockReset();

        updateDay = vi.fn((request: UpdateDay_Request) => Promise.resolve(new TimeTrackingDay(request)));
        getWeek = vi.fn(() => Promise.resolve(createWeek()));
        const clientMock = {
            updateDay: updateDay,
            getAllTopics: vi.fn(() => Promise.resolve([])),
            getCurrentWeek: vi.fn(() => Promise.resolve(createWeek())),
            getWeek: getWeek
        };

        const app = createApp({});
        const pinia = createPinia();
        app.use(pinia);
        app.provide('TimeTrackClient', clientMock);
        setActivePinia(pinia);

        store = app.runWithContext(() => useTimeTrackingStore());
        await store.fetchCurrentWeek();
        store.selectMonday();
        await nextTick();
    });

    afterEach(() => {
        store.$dispose(); // <-- Removes window / document listeners of the store
        vi.useRealTimers();
    });

    async function changeDescription(description: string) {
        if (!store.selectedEntry) {
            store.addNewEntry();
        }
        store.selectedEntry!.description = description;
        await nextTick();
    }

    function lastSentDescription(): string | undefined {
        const request = updateDay.mock.calls[updateDay.mock.calls.length - 1]?.[0] as UpdateDay_Request | undefined;
        return request?.entries?.[0]?.description;
    }

    it('sends a single change 1000 ms after the change', async () => {
        await changeDescription('A');

        await vi.advanceTimersByTimeAsync(999);
        expect(updateDay).not.toHaveBeenCalled();

        await vi.advanceTimersByTimeAsync(1);
        expect(updateDay).toHaveBeenCalledTimes(1);
        expect(lastSentDescription()).toBe('A');
    });

    it('resets the wait time on further changes', async () => {
        await changeDescription('A');
        await vi.advanceTimersByTimeAsync(500);
        await changeDescription('AB');
        await vi.advanceTimersByTimeAsync(500);
        await changeDescription('ABC');

        await vi.advanceTimersByTimeAsync(999);
        expect(updateDay).not.toHaveBeenCalled();

        await vi.advanceTimersByTimeAsync(1);
        expect(updateDay).toHaveBeenCalledTimes(1);
        expect(lastSentDescription()).toBe('ABC');
    });

    it('sends the update at most 5000 ms after the first change of a burst', async () => {
        await changeDescription('0');
        for (let loop = 1; loop <= 6; loop++) {
            await vi.advanceTimersByTimeAsync(800);
            await changeDescription(loop.toString());
        }
        // t = 4800 ms
        expect(updateDay).not.toHaveBeenCalled();

        await vi.advanceTimersByTimeAsync(199);
        expect(updateDay).not.toHaveBeenCalled();

        await vi.advanceTimersByTimeAsync(1);
        expect(updateDay).toHaveBeenCalledTimes(1);
        expect(lastSentDescription()).toBe('6');

        // Following changes start a new burst
        await changeDescription('7');
        await vi.advanceTimersByTimeAsync(1000);
        expect(updateDay).toHaveBeenCalledTimes(2);
        expect(lastSentDescription()).toBe('7');
    });

    it('sends a change at 4900 ms at 5000 ms', async () => {
        await changeDescription('A');
        for (let loop = 0; loop < 7; loop++) {
            await vi.advanceTimersByTimeAsync(700);
            await changeDescription(`A${loop}`);
        }
        // t = 4900 ms
        expect(updateDay).not.toHaveBeenCalled();

        await vi.advanceTimersByTimeAsync(100);
        expect(updateDay).toHaveBeenCalledTimes(1);
        expect(lastSentDescription()).toBe('A6');

        await vi.advanceTimersByTimeAsync(2000);
        expect(updateDay).toHaveBeenCalledTimes(1);
    });

    it('sends the last valid state when the current state is invalid', async () => {
        await changeDescription('Valid');
        store.selectedEntry!.effortInHours = -1;
        await nextTick();

        await vi.advanceTimersByTimeAsync(1000);
        expect(updateDay).toHaveBeenCalledTimes(1);
        expect(lastSentDescription()).toBe('Valid');
        const request = updateDay.mock.calls[0]![0] as UpdateDay_Request;
        expect(request.entries![0]!.effortInHours).toBe(0);
    });

    it('flushPendingUpdate sends immediately and clears the timers', async () => {
        await changeDescription('A');

        await store.flushPendingUpdate();
        expect(updateDay).toHaveBeenCalledTimes(1);

        await vi.advanceTimersByTimeAsync(6000);
        expect(updateDay).toHaveBeenCalledTimes(1);
    });

    it('flushPendingUpdate does nothing without pending changes', async () => {
        await store.flushPendingUpdate();
        expect(updateDay).not.toHaveBeenCalled();
        expect(store.hasUnsavedChanges()).toBe(false);
    });

    it('selecting another day sends the pending update immediately', async () => {
        await changeDescription('A');

        store.selectTuesday();
        await vi.advanceTimersByTimeAsync(0);

        expect(updateDay).toHaveBeenCalledTimes(1);
        const request = updateDay.mock.calls[0]![0] as UpdateDay_Request;
        expect(request.date).toBe('2024-12-16');
    });

    it('serializes updates', async () => {
        const deferreds: Deferred[] = [];
        updateDay.mockImplementation(() => new Promise<void>((resolve, reject) => {
            deferreds.push({ resolve, reject });
        }));

        await changeDescription('A');
        void store.flushPendingUpdate();
        await vi.advanceTimersByTimeAsync(0);
        expect(updateDay).toHaveBeenCalledTimes(1);

        await changeDescription('B');
        const secondFlush = store.flushPendingUpdate();
        await vi.advanceTimersByTimeAsync(0);
        expect(updateDay).toHaveBeenCalledTimes(1); // Second update waits for the first one
        expect(store.hasUnsavedChanges()).toBe(true);

        deferreds[0]!.resolve();
        await vi.advanceTimersByTimeAsync(0);
        expect(updateDay).toHaveBeenCalledTimes(2);
        expect(lastSentDescription()).toBe('B');

        deferreds[1]!.resolve();
        await secondFlush;
        expect(store.hasUnsavedChanges()).toBe(false);
    });

    it('shows an error and keeps the chain working when an update fails', async () => {
        updateDay.mockImplementationOnce(() => Promise.reject(new Error('Mocked error')));

        await changeDescription('A');
        await store.flushPendingUpdate();
        expect(toastAdd).toHaveBeenCalledTimes(1);

        await changeDescription('B');
        await store.flushPendingUpdate();
        expect(updateDay).toHaveBeenCalledTimes(2);
        expect(lastSentDescription()).toBe('B');
        expect(store.hasUnsavedChanges()).toBe(false);
    });

    it('sends a pending change of another day before scheduling the new change', async () => {
        await changeDescription('Monday');

        // Another day is changed without the select functions (e.g. a day of a newly loaded week)
        store.selectedDay = store.currentWeek!.tuesday;
        store.selectedEntry = null;
        await nextTick();
        await changeDescription('Tuesday');

        expect(updateDay).toHaveBeenCalledTimes(1);
        const firstRequest = updateDay.mock.calls[0]![0] as UpdateDay_Request;
        expect(firstRequest.date).toBe('2024-12-16');
        expect(lastSentDescription()).toBe('Monday');

        await vi.advanceTimersByTimeAsync(1000);
        expect(updateDay).toHaveBeenCalledTimes(2);
        const secondRequest = updateDay.mock.calls[1]![0] as UpdateDay_Request;
        expect(secondRequest.date).toBe('2024-12-17');
        expect(lastSentDescription()).toBe('Tuesday');
    });

    it('sends the pending update before fetching a week', async () => {
        await changeDescription('A');

        await store.fetchWeek(2024, 52);

        expect(updateDay).toHaveBeenCalledTimes(1);
        expect(getWeek).toHaveBeenCalledTimes(1);
        expect(updateDay.mock.invocationCallOrder[0]!)
            .toBeLessThan(getWeek.mock.invocationCallOrder[0]!);
    });

    it('does not fetch the week before the pending update is completed', async () => {
        const deferreds: Deferred[] = [];
        updateDay.mockImplementation(() => new Promise<void>((resolve, reject) => {
            deferreds.push({ resolve, reject });
        }));
        await changeDescription('A');

        const fetchPromise = store.fetchWeek(2024, 52);
        await vi.advanceTimersByTimeAsync(0);
        expect(updateDay).toHaveBeenCalledTimes(1);
        expect(getWeek).not.toHaveBeenCalled();

        deferreds[0]!.resolve();
        await fetchPromise;
        expect(getWeek).toHaveBeenCalledTimes(1);
    });

    it('sends the pending update on beforeunload without asking the user', async () => {
        await changeDescription('A');

        const event = new Event('beforeunload', { cancelable: true });
        window.dispatchEvent(event);

        expect(updateDay).toHaveBeenCalledTimes(1); // <-- Request is started synchronously
        expect(event.defaultPrevented).toBe(false);
    });

    it('asks the user on beforeunload when an update is queued behind another one', async () => {
        updateDay.mockImplementation(() => new Promise<void>(() => { /* never completes */ }));
        await changeDescription('A');
        void store.flushPendingUpdate();
        await changeDescription('B');

        const event = new Event('beforeunload', { cancelable: true });
        window.dispatchEvent(event);

        expect(updateDay).toHaveBeenCalledTimes(1);
        expect(event.defaultPrevented).toBe(true);
    });

    it('removes its listeners when disposed', async () => {
        await changeDescription('A');
        store.$dispose();

        window.dispatchEvent(new Event('pagehide'));

        expect(updateDay).not.toHaveBeenCalled();
    });
});

