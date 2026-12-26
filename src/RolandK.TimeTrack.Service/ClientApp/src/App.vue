<script setup lang="ts">
  import {ref} from "vue";
  import {useRoute} from "vue-router";
  import StatusComponent from "@/views/StatusComponent.vue";
  import FooterComponent from "@/views/FooterComponent.vue";
  
  const menuItems = ref([{
      label: 'TimeTracking',
      icon: 'pi pi-home',
      route: '/',
      activeRouteNames: ['TimeTracking', 'TimeTrackingWeek']
    },{
      label: 'Topics',
      icon: 'pi pi-home',
      route: '/topics',
      activeRouteNames: ['Topics']
    }]);
  
  const route = useRoute();
  
  function isMenuItemActive(activeRouteNames: string[] | undefined): boolean {
    if (!activeRouteNames || !route.name) { return false; }
    return activeRouteNames.includes(route.name.toString());
  }
</script>

<template>
  <Menubar :model="menuItems" :dt="{ item: { gap: '0' } }">
    <template #start>
      <img width="40" height="40" src="/RKTimeTrack.svg" alt="">
      &nbsp;&nbsp;
      <b>RolandK TimeTrack</b>
      &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;
    </template>
    <template #item="{ item, props }">
      <router-link v-slot="{ href, navigate }" :to="item.route" custom>
        <a :href="href" v-bind="props.action" :class="{ 'menu-link-active': isMenuItemActive(item.activeRouteNames) }"
           :aria-current="isMenuItemActive(item.activeRouteNames) ? 'page' : undefined" @click="navigate">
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
  [data-bs-theme="light"] body {
    background-color: var(--bs-gray-100);
  }

  [data-bs-theme="light"] .p-menubar {
    background-color: var(--bs-gray-200);
  }

  .menu-link-active {
    background-color: #00ccff88;
    border-radius: 6px;
  }
</style>
