<script setup lang="ts">
  import {computed} from "vue";
  import {useTopicStore} from "@/stores/topic-store";
  import {useUiOptionsStore} from "@/stores/ui-options-store";
  import type {TimeTrackingTopic} from "@/services/time-track-client.generated";

  const PROJECT_NAME_PATTERN = /^(\d{4})-(\d+)(?!\d)/;

  const topicStore = useTopicStore();
  const uiOptionsStore = useUiOptionsStore();

  // Topics of this category are shown first. If null, then no special handling
  const projectCategory = computed(() => uiOptionsStore.options?.topicsPage?.projectCategory ?? null);

  function compareText(a: string | undefined, b: string | undefined): number {
    return (a ?? "").localeCompare(b ?? "", undefined, {sensitivity: 'base'});
  }

  function parseProjectName(name: string | undefined): { year: number, number: number } | null {
    const match = PROJECT_NAME_PATTERN.exec(name ?? "");
    if (!match) { return null; }
    return { year: Number(match[1]), number: Number(match[2]) };
  }

  function compareProjects(a: TimeTrackingTopic, b: TimeTrackingTopic): number {
    const projectA = parseProjectName(a.name);
    const projectB = parseProjectName(b.name);
    if (projectA && projectB) {
      if (projectA.year !== projectB.year) { return projectB.year - projectA.year; }
      if (projectA.number !== projectB.number) { return projectB.number - projectA.number; }
      return compareText(a.name, b.name);
    }
    if (projectA) { return -1; }
    if (projectB) { return 1; }
    return compareText(a.name, b.name);
  }

  function compareTopics(a: TimeTrackingTopic, b: TimeTrackingTopic): number {
    const category = projectCategory.value;
    const isProjectA = category !== null && a.category === category;
    const isProjectB = category !== null && b.category === category;
    if (isProjectA && isProjectB) { return compareProjects(a, b); }
    if (isProjectA) { return -1; }
    if (isProjectB) { return 1; }

    const categoryResult = compareText(a.category, b.category);
    if (categoryResult !== 0) { return categoryResult; }
    return compareText(a.name, b.name);
  }

  const sortedTopics = computed(() => [...topicStore.topics].sort(compareTopics));
</script>

<template>
  <div class="container">
    <div class="row pt-5 text-center">
      <h2>Topics</h2>
    </div>
    <div class="row">
      <DataTable v-if="topicStore.topics && uiOptionsStore.isLoaded"
                 :value="sortedTopics"
                 :size="'small'"
                 selectionMode="single"
                 editMode="cell"
                 resizableColumns
                 columnResizeMode="fit">
        <Column field="category"
                header="Category"
                style="width: 11rem"/>
        <Column field="name"
                header="Name"/>
        <Column field="canBeInvoiced"
                header="Can be invoiced?"
                style="width: 10rem">
          <template #body="{ data }">{{ data.canBeInvoiced ? "\u2713" : "" }}</template>
        </Column>
        <Column field="budget"
                header="Budget"
                style="width: 10%"/>
        <Column field="startDate"
                header="Start Date"
                style="width: 10%"/>
        <Column field="endDate"
                header="End Date"
                style="width: 10%"/>
      </DataTable>
    </div>
  </div>
</template>

<style scoped>

</style>