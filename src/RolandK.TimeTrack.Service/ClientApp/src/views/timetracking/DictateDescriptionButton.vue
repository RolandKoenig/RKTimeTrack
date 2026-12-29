<script setup lang="ts">
  import {onBeforeUnmount, watch} from "vue";
  import {useSpeechRecognition} from "@vueuse/core";
  import IconMicrophone from "@/components/icons/IconMicrophone.vue";
  import IconStop from "@/components/icons/IconStop.vue";

  // Minimal shape of the SpeechRecognitionEvent (not part of TypeScript's lib.dom)
  interface DictationResultEvent extends Event {
    resultIndex: number;
    results: SpeechRecognitionResultList;
  }

  const emit = defineEmits<{
    descriptionDictated: [text: string],
    interimTextChanged: [text: string],
    errorOccurred: [message: string],
    listeningChanged: [isListening: boolean]
  }>()

  const {isSupported, isListening, recognition, error, start, stop} = useSpeechRecognition({
    lang: navigator.language || "en-US",
    continuous: true,
    interimResults: true
  });

  // Own listener for results, because we need every final result (not only the latest one)
  function onResult(event: Event){
    const resultEvent = event as DictationResultEvent;
    let interimText = "";
    for(let i = resultEvent.resultIndex; i < resultEvent.results.length; i++){
      const result = resultEvent.results[i];
      if(!result || result.length === 0){ continue; }

      const transcript = result[0]!.transcript.trim();
      if(!transcript){ continue; }

      if(result.isFinal){
        emit('descriptionDictated', transcript);
      } else {
        interimText = interimText ? `${interimText} ${transcript}` : transcript;
      }
    }
    emit('interimTextChanged', interimText);
  }
  recognition?.addEventListener('result', onResult);

  watch(isListening, (newValue) => {
    emit('listeningChanged', newValue);
    if(!newValue){ emit('interimTextChanged', ""); }
  });

  watch(error, (newError) => {
    if(!newError){ return; }
    switch(newError.error){
      case "not-allowed":
      case "service-not-allowed":
        emit('errorOccurred', "Access to the microphone was denied.");
        break;
      case "no-speech":
        emit('errorOccurred', "No speech was detected.");
        break;
      case "audio-capture":
        emit('errorOccurred', "No microphone was found.");
        break;
      case "network":
        emit('errorOccurred', "Speech recognition is not reachable (network error).");
        break;
      case "aborted":
        break;
      default:
        emit('errorOccurred', `Speech recognition failed (${newError.error}).`);
        break;
    }
  });

  function toggleDictation(){
    if(isListening.value){
      stop();
    } else {
      emit('errorOccurred', "");
      start();
    }
  }

  onBeforeUnmount(() => {
    recognition?.removeEventListener('result', onResult);
    stop();
  });
</script>

<template>
  <Button v-if="isSupported"
          id="current-row-dictate-description"
          text
          :severity="isListening ? 'danger' : undefined"
          :class="{ 'is-listening': isListening }"
          :aria-label="isListening ? 'Stop dictation' : 'Start dictation'"
          :title="isListening ? 'Stop dictation' : 'Start dictation'"
          :aria-pressed="isListening"
          @click="toggleDictation">
    <IconStop v-if="isListening" size="small" />
    <IconMicrophone v-else size="small" />
  </Button>
</template>

<style scoped>
  .is-listening{
    animation: dictation-pulse 1.2s ease-in-out infinite;
  }

  @keyframes dictation-pulse {
    0%, 100% { opacity: 1; }
    50% { opacity: 0.4; }
  }
</style>
