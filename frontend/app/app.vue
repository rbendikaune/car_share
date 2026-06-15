<template>
  <UApp>
    <div class="min-h-screen bg-gray-50 dark:bg-gray-950">
      <header class="border-b border-gray-200 dark:border-gray-800 bg-white dark:bg-gray-900">
        <div class="max-w-4xl mx-auto px-6 py-4 flex items-center gap-3">
          <UIcon name="i-lucide-car-front" class="text-2xl text-primary" />
          <h1 class="font-semibold text-lg">Pelitar Car Share</h1>
        </div>
      </header>
      <main class="max-w-4xl mx-auto px-6 py-8">
        <NuxtPage />
      </main>
    </div>
  </UApp>
</template>
