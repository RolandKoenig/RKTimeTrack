<script setup lang="ts">
  import {useTimeTrackingStore} from "@/stores/time-tracking-store";
  import TimeTrackingDayButton from "./TimeTrackingDayButton.vue";
  import IconMoveLeft from "@/components/icons/IconMoveLeft.vue";
  import IconMoveRight from "@/components/icons/IconMoveRight.vue";
  import {useRouter} from "vue-router";
  import type {YearAndWeek} from "@/util/week-navigation-util";
  
  const timeTrackingStore = useTimeTrackingStore();
  const router = useRouter();
  
  async function navigateToWeek(getTarget: () => Promise<YearAndWeek | null>) {
    if (timeTrackingStore.isLoading) { return; }
    
    const target = await getTarget();
    if (!target) { return; }
    
    await router.push({
      name: 'TimeTrackingWeek',
      params: { year: target.year.toString(), week: target.week.toString() }
    });
  }
  
  function goOneWeekBack() {
    return navigateToWeek(timeTrackingStore.getWeekBeforeThisWeek);
  }
  
  function goOneWeekForward() {
    return navigateToWeek(timeTrackingStore.getWeekAfterThisWeek);
  }
</script>

<template>
  <div v-if="timeTrackingStore.currentWeek"
       class="navigation-container">
    <Button text
            id="go_one_week_back"
            @click="goOneWeekBack">
      <IconMoveLeft />
    </Button>

    <TimeTrackingDayButton :time-tracking-day="timeTrackingStore.currentWeek.monday"
                           :is-selected="timeTrackingStore.currentWeek.monday == timeTrackingStore.selectedDay"
                           @click="timeTrackingStore.selectMonday" />
    <TimeTrackingDayButton :time-tracking-day="timeTrackingStore.currentWeek.tuesday"
                           :is-selected="timeTrackingStore.currentWeek.tuesday == timeTrackingStore.selectedDay"
                           @click="timeTrackingStore.selectTuesday" />
    <TimeTrackingDayButton :time-tracking-day="timeTrackingStore.currentWeek.wednesday"
                           :is-selected="timeTrackingStore.currentWeek.wednesday == timeTrackingStore.selectedDay"
                           @click="timeTrackingStore.selectWednesday" />
    <TimeTrackingDayButton :time-tracking-day="timeTrackingStore.currentWeek.thursday"
                           :is-selected="timeTrackingStore.currentWeek.thursday == timeTrackingStore.selectedDay"
                           @click="timeTrackingStore.selectThursday" />
    <TimeTrackingDayButton :time-tracking-day="timeTrackingStore.currentWeek.friday"
                           :is-selected="timeTrackingStore.currentWeek.friday == timeTrackingStore.selectedDay"
                           @click="timeTrackingStore.selectFriday" />
    <TimeTrackingDayButton :time-tracking-day="timeTrackingStore.currentWeek.saturday"
                           :is-selected="timeTrackingStore.currentWeek.saturday == timeTrackingStore.selectedDay"
                           @click="timeTrackingStore.selectSaturday" />
    <TimeTrackingDayButton :time-tracking-day="timeTrackingStore.currentWeek.sunday"
                           :is-selected="timeTrackingStore.currentWeek.sunday == timeTrackingStore.selectedDay"
                           @click="timeTrackingStore.selectSunday" />

    <Button text
            id="go_one_week_forward"
            @click="goOneWeekForward">
      <IconMoveRight />
    </Button>
  </div>
</template>

<style scoped>
  div.navigation-container{
    display: flex;
    justify-content: center;
  }

  button, div.buttonBorder{
    margin: 1rem;
  }
</style>