<script setup lang="ts">
  import {ref} from "vue";
  import StatusComponent from "@/views/StatusComponent.vue";
  import FooterComponent from "@/views/FooterComponent.vue";
  
  const menuItems = ref([{
      label: 'TimeTracking',
      icon: 'pi pi-home',
      route: '/'
    },{
      label: 'Topics',
      icon: 'pi pi-home',
      route: '/topics'
    }]);
</script>

<template>
  <Menubar :model="menuItems">
    <template #start>
      <img width="40" height="40" src="/RKTimeTrack.svg" alt="">
      &nbsp;&nbsp;
      <b>RolandK TimeTrack</b>
    </template>
    <template #item="{ item, props }">
      <router-link v-slot="{ href, navigate, isExactActive }" :to="item.route" custom>
        <a :href="href" v-bind="props.action" :class="{ 'menu-link-active': isExactActive }"
           :aria-current="isExactActive ? 'page' : undefined" @click="navigate">
          <span :class="item.icon"></span>
          <span class="ml-2">{{ item.label }}</span>
        </a>
      </router-link>
    </template>
    <template #end>
      <div class="d-flex">
        <StatusComponent />
      </div>
    </template>
  </Menubar>
  
  <RouterView />
  
  <Toast />
  
  <FooterComponent />

</template>

<style>
.menu-link-active {
  background-color: #dbeafe;
  color: #1e3a5f;
  border-radius: 6px;
}

.p-color-mode-dark .menu-link-active {
  background-color: #164e63;
  color: #fff;
}
</style>
