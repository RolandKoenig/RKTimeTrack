<script setup lang="ts">
  import {useTimeTrackingStore} from "@/stores/time-tracking-store";
  import {required, minValue} from "@vuelidate/validators";
  import {useVuelidate} from "@vuelidate/core";
  import {computed, ref, watch} from "vue";
  import IconCopyRight from "@/components/icons/IconCopyRight.vue";
  import SearchOldEntriesButton from "@/views/timetracking/SearchOldEntriesButton.vue";
  import DictateDescriptionButton from "@/views/timetracking/DictateDescriptionButton.vue";
  
  const timeTrackingStore = useTimeTrackingStore();
  
  const wrappedEffortInHours = computed({
    get() {
      return timeTrackingStore.selectedEntry?.effortInHours ?? 0;
    },
    set(newValue) {
      if(timeTrackingStore.selectedEntry){
        timeTrackingStore.selectedEntry.effortInHours = Math.round(newValue * 4) / 4;
      }
    }
  })
  
  const wrappedEffortBilled = computed({
    get() {
      return timeTrackingStore.selectedEntry?.effortBilled ?? 0;
    },
    set(newValue) {
      if(timeTrackingStore.selectedEntry){
        timeTrackingStore.selectedEntry.effortBilled = Math.round(newValue * 4) / 4;
      }
    }
  })

  const wrappedBillingMultiplier = computed({
    get() {
      return timeTrackingStore.selectedEntry?.billingMultiplier ?? 1;
    },
    set(newValue) {
      if(timeTrackingStore.selectedEntry){
        timeTrackingStore.selectedEntry.billingMultiplier = Math.round(newValue / 0.05) * 0.05;
      }
    }
  })
  
  // Configure validation
  const validationRules = {
    selectedEntry: {
      topic: {
        category: { },
        name: { },
      },
      effortInHours: { required, minValue: minValue(0) },
      effortBilled: { required, minValue: minValue(0) },
      billingMultiplier: { required, minValue: minValue(0.05) },
      type: { required },
      description: { }
    }
  }
  const v$ = useVuelidate(validationRules, timeTrackingStore);
  
  function descriptionSelected(description: string){
    if(!timeTrackingStore.selectedEntry){ return; }
    timeTrackingStore.selectedEntry.description = description;
  }

  // Dictation of the description
  const dictationInterimText = ref("");
  const dictationErrorMessage = ref("");
  const isDictating = ref(false);

  function descriptionDictated(text: string){
    if(!timeTrackingStore.selectedEntry){ return; }

    const currentDescription = timeTrackingStore.selectedEntry.description ?? "";
    if(!currentDescription.trim()){
      timeTrackingStore.selectedEntry.description = text;
    } else if(/\s$/.test(currentDescription)){
      timeTrackingStore.selectedEntry.description = currentDescription + text;
    } else {
      timeTrackingStore.selectedEntry.description = `${currentDescription} ${text}`;
    }
  }

  watch(() => timeTrackingStore.selectedEntry?.id, () => {
    dictationInterimText.value = "";
    dictationErrorMessage.value = "";
    isDictating.value = false;
  });
</script>

<template>
  <form v-if="timeTrackingStore.selectedEntry">
    <div class="row">
      <div class="col-6 mb-3">
        <label for="selected-entry-topic-category" class="form-label">Category</label>
        <Select id="selected-entry-topic-category"
                variant="filled"
                v-model="timeTrackingStore.selectedEntry.topicCategory"
                :options="timeTrackingStore.availableTopicCategories"
                @change="timeTrackingStore.selectedEntryCategoryChanged"
                :invalid="v$.selectedEntry.topic.category.$invalid"/>
        <div v-for="error of v$.selectedEntry.topic.category.$silentErrors" :key="error.$uid">
          <div class="error-msg">{{ error.$message }}</div>
        </div>
      </div>
      <div class="col-6 mb-3">
        <label for="selected-entry-topic-name" class="form-label">Name</label>
        <Select id="selected-entry-topic-name"
                variant="filled"
                v-model="timeTrackingStore.selectedEntry.topicName"
                :options="timeTrackingStore.availableTopicNames"
                :invalid="v$.selectedEntry.topic.name.$invalid"/>
        <div v-for="error of v$.selectedEntry.topic.name.$silentErrors" :key="error.$uid">
          <div class="error-msg">{{ error.$message }}</div>
        </div>
      </div>
    </div>
    
    <div class="row">
      <div class="col-6 mb-3">
        <label for="current-row-effort" class="form-label">Effort (h)</label>
        <div class="editor-and-button-container">
          <div class="input-container">
            <InputNumber id="current-row-effort"
                         v-model.lazy="wrappedEffortInHours"
                         :minFractionDigits="0"
                         :maxFractionDigits="2"
                         :invalid="v$.selectedEntry.effortInHours.$invalid"
                         showButtons 
                         :step="0.25"/>
            <div v-for="error of v$.selectedEntry.effortInHours.$silentErrors" :key="error.$uid">
              <div class="error-msg">{{ error.$message }}</div>
            </div>
          </div>
          <div>
            <Button text
                    id="current-row-copy-effort-to-billed"
                    :disabled="!timeTrackingStore.canCurrentTopicBeInvoiced">
              <IconCopyRight size="small"
                             @click="timeTrackingStore.copyEffortToEffortBilled()"/>
            </Button>
          </div>
        </div>
      </div>
      <div class="col-3 mb-3">
        <label for="current-row-billed" class="form-label">Billed (h)</label>
        <InputNumber id="current-row-billed"
                     v-model.lazy="wrappedEffortBilled"
                     :minFractionDigits="0"
                     :maxFractionDigits="2"
                     :invalid="v$.selectedEntry.effortBilled.$invalid"
                     showButtons 
                     :step="0.25"
                     :disabled="!timeTrackingStore.canCurrentTopicBeInvoiced" />
        <div v-for="error of v$.selectedEntry.effortBilled.$silentErrors" :key="error.$uid">
          <div class="error-msg">{{ error.$message }}</div>
        </div>
      </div>
      <div class="col-3 mb-3">
        <label for="current-row-billing-multiplier" class="form-label">Billing Multiplier</label>
        <InputNumber id="current-row-billing-multiplier"
                     v-model.lazy="wrappedBillingMultiplier"
                     :minFractionDigits="0"
                     :maxFractionDigits="2"
                     :invalid="v$.selectedEntry.billingMultiplier.$invalid"
                     showButtons
                     :step="0.05"
                     :disabled="(!timeTrackingStore.canCurrentTopicBeInvoiced)||(wrappedEffortBilled<=0)" />
        <div v-for="error of v$.selectedEntry.billingMultiplier.$silentErrors" :key="error.$uid">
          <div class="error-msg">{{ error.$message }}</div>
        </div>
      </div>
    </div>
    
    <div clas="row">
      <div class="col-6 mb-3">
        <label for="current-row-entrytype" class="form-label">Entry Type</label>
        <Select id="selected-entry-entrytype"
                variant="filled"
                v-model="timeTrackingStore.selectedEntry.type"
                :options="timeTrackingStore.entryTypeValues"
                :invalid="v$.selectedEntry.type.$invalid"/>
        <div v-for="error of v$.selectedEntry.type.$silentErrors" :key="error.$uid">
          <div class="error-msg">{{ error.$message }}</div>
        </div>
      </div>
    </div>
    
    <div class="row">
      <div class="col-12 mb-3">
        <div class="editor-and-button-container">
          <label for="current-row-description" class="form-label">Description</label>
          <div class="align-self-end">
            <DictateDescriptionButton :key="timeTrackingStore.selectedEntry.id"
                                      @description-dictated="descriptionDictated"
                                      @interim-text-changed="(text) => dictationInterimText = text"
                                      @error-occurred="(message) => dictationErrorMessage = message"
                                      @listening-changed="(listening) => isDictating = listening"/>
            <SearchOldEntriesButton @description-selected="descriptionSelected"/>
          </div>
        </div>
        <Textarea id="current-row-description"
                  v-model.lazy="timeTrackingStore.selectedEntry.description"
                  rows="6"
                  :readonly="isDictating"
                  :invalid="v$.selectedEntry.description.$invalid"/>
        <div v-if="dictationInterimText"
             id="current-row-dictation-interim"
             class="dictation-interim">{{ dictationInterimText }}</div>
        <div v-if="dictationErrorMessage"
             id="current-row-dictation-error"
             class="error-msg">{{ dictationErrorMessage }}</div>
        <div v-for="error of v$.selectedEntry.description.$silentErrors" :key="error.$uid">
          <div class="error-msg">{{ error.$message }}</div>
        </div>
      </div>
    </div>
  </form>
  <span class="small">Dictation uses your browser's built-in speech recognition (Web Speech API). Depending on your browser, your voice may be sent to the browser vendor's servers (e.g. Google, Apple or Microsoft) for processing. TimeTrack only receives the resulting text.</span>
</template>

<style scoped>
  div.editor-and-button-container{
    display: flex;
    justify-content: space-between;
    align-items: center;
  }
  
  div.input-container{
    width: 100%;
  }

  input.p-inputtext, span.p-inputnumber, textarea.p-textarea, div.p-select{
    width: 100%;
  }
  
  div.dictation-interim{
    color: var(--bs-secondary-color);
    font-style: italic;
  }

  div.error-msg{
    color: var(--bs-danger-text-emphasis);
  }
</style>