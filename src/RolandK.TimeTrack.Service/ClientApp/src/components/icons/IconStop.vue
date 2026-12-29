<script setup lang="ts">
  import {useIconSizeMapping} from "@/components/icons/icon-defaults";

  const props = defineProps({
    size: {
      type: String,
      default: "normal"
    }});
  
  const {width, height} = useIconSizeMapping(props.size);
</script>

<template>
  <svg xmlns="http://www.w3.org/2000/svg"
       :width="width" :height="height"
       viewBox="0 0 384 512"
       fill="currentColor"
       data-testid="icon-stop">
    <!--!Font Awesome Free 6.7.2 by @fontawesome - https://fontawesome.com License - https://fontawesome.com/license/free Copyright 2024 Fonticons, Inc.-->
    <path d="M0 128C0 92.7 28.7 64 64 64l256 0c35.3 0 64 28.7 64 64l0 256c0 35.3-28.7 64-64 64L64 448c-35.3 0-64-28.7-64-64L0 128z"/>
  </svg>
</template>
