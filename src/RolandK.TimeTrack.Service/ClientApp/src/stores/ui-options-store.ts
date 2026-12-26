import {defineStore} from "pinia";
import {computed, inject, shallowRef, type Ref} from "vue";
import {TimeTrackClient, UiOptions, UiTopicsPageOptions} from "@/services/time-track-client.generated";

/**
 * Holds the UI options of all views. Each view reads its own sub-object (e.g. options.topicsPage).
 */
export const useUiOptionsStore = defineStore('uiOptionsStore', () => {
    const timeTrackClient = inject<TimeTrackClient>("TimeTrackClient")!;
    const options: Ref<UiOptions | null> = shallowRef(null);
    const isLoaded = computed(() => options.value !== null);

    async function fetchInitialData() {
        try {
            options.value = await timeTrackClient.getUiOptions();
        } catch (e) {
            console.error("Failed to fetch UI options, using defaults", e);
            options.value = new UiOptions({
                topicsPage: new UiTopicsPageOptions({ projectCategory: undefined })
            });
        }
    }

    // Trigger initialization
    fetchInitialData();

    return {
        options,
        isLoaded
    }
});
