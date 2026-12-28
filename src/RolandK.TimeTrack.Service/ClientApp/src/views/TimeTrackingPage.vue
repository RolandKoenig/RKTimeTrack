<script setup lang="ts">
  import {useTimeTrackingStore} from "@/stores/time-tracking-store";
  import WeekDaySelectionView from "./timetracking/WeekDaySelectionView.vue";
  import DayEntrySelectionView from "./timetracking/DayEntrySelectionView.vue";
  import DayEntryEditView from "./timetracking/DayEntryEditView.vue";
  import DayProjectOverviewView from "@/views/timetracking/DayProjectOverviewView.vue";
  import {computed, watch} from "vue";
  import {onBeforeRouteLeave, onBeforeRouteUpdate, useRoute, useRouter} from "vue-router";
  import {parseRouteNumber} from "@/util/week-navigation-util";
  import WeekSummaryRowView from "@/views/timetracking/WeekSummaryRowView.vue";
  
  function getWeekdayName(dateString: string | null | undefined): string {
    if (!dateString){ return ""; }
    
    const parts = dateString.split('-');
    const year = parseInt(parts[0] ?? "2025");
    const month = parseInt(parts[1] ?? "1") - 1; // JavaScript months are zero-based
    const day = parseInt(parts[2] ?? "1");
    const date = new Date(year, month, day);
    
    const weekdays = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
    
    return weekdays[date.getDay()] ?? "Sunday";
  }
  
  const currentWeekDay = computed(
      () => getWeekdayName(timeTrackingStore.selectedDay?.date)
  )
  
  const currentDayHasBilledRows = computed(
      () => {
        if (!timeTrackingStore.selectedDay) { return false; }
        return timeTrackingStore.selectedDay.entries.some(
            entry => !!entry.effortBilled
        );
      }
  )
  
  const timeTrackingStore = useTimeTrackingStore();
  const route = useRoute();
  const router = useRouter();
  
  /**
   * The route is the only source of truth for the displayed week.
   *  - /                           -> current week
   *  - /timetracking/{year}/{week} -> given week (redirects to the nearest valid week, if out of range)
   */
  let lastRouteChangeId = 0;
  
  async function fetchWeekFromRoute() {
    if (route.name !== 'TimeTracking' && route.name !== 'TimeTrackingWeek') { return; }
    
    // Ignore results of outdated route changes (e.g. fast navigation through the browser history)
    const routeChangeId = ++lastRouteChangeId;
    const isOutdated = () => routeChangeId !== lastRouteChangeId;
    
    if (route.name === 'TimeTracking') {
      await timeTrackingStore.fetchCurrentWeek();
      return;
    }
    
    const routeYear = parseRouteNumber(route.params.year);
    const routeWeek = parseRouteNumber(route.params.week);
    const resolved = await timeTrackingStore.resolveValidWeek(routeYear, routeWeek);
    if (isOutdated()) { return; }
    if (resolved.year !== routeYear || resolved.week !== routeWeek) {
      await replaceWeekRoute(resolved.year, resolved.week);
      return;
    }
    
    await timeTrackingStore.fetchWeek(resolved.year, resolved.week);
    
    // Normalize the url, if the backend corrected the week (e.g. week 53 which belongs to the next year)
    if (isOutdated()) { return; }
    const fetchedWeek = timeTrackingStore.currentWeek;
    if (fetchedWeek && 
        (fetchedWeek.year !== resolved.year || fetchedWeek.weekNumber !== resolved.week)) {
      await replaceWeekRoute(fetchedWeek.year, fetchedWeek.weekNumber);
    }
  }
  
  async function replaceWeekRoute(year: number, week: number) {
    await router.replace({
      name: 'TimeTrackingWeek',
      params: { year: year.toString(), week: week.toString() }
    });
  }
  
  // Send pending updates before another week is fetched or the page is left
  onBeforeRouteUpdate(() => timeTrackingStore.flushPendingUpdate());
  onBeforeRouteLeave(() => timeTrackingStore.flushPendingUpdate());
  
  watch(
      () => [route.name, route.params.year, route.params.week],
      () => {
        // noinspection JSIgnoredPromiseFromCall
        fetchWeekFromRoute();
      },
      { immediate: true });
</script>

<template>
  <div class="container">
    
    <!-- header -->
    <div class="row pt-5 text-center">
      <h2 v-if="timeTrackingStore.currentWeek">
        Year {{timeTrackingStore.currentWeek.year}}, Week {{timeTrackingStore.currentWeek.weekNumber}}
      </h2>
    </div>
    <div class="row py-1 text-center"
         v-if="timeTrackingStore.selectedDay">
      <h4>
        {{  timeTrackingStore.selectedDay.date }}
        <span v-if="currentWeekDay"> ({{ currentWeekDay }})</span>
      </h4>
    </div>
    
    <!-- week/day selection -->
    <div class="row">
      <WeekDaySelectionView />
    </div>
    
    <!-- week summary -->
    <div class="row">
      <WeekSummaryRowView />
    </div>
    
    <!-- day entry selection -->
    <div v-if="timeTrackingStore.selectedDay"
         class="row py-4">
      <DayEntrySelectionView />
    </div>

    <!-- day entry edit -->
    <div v-if="timeTrackingStore.selectedEntry"
         class="row py-4">
      <DayEntryEditView />
    </div>
    
    <!-- project overview -->
    <div v-if="currentDayHasBilledRows" 
         class="row py-4">
      <DayProjectOverviewView />
    </div>

  </div>
</template>