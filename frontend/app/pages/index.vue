<script setup lang="ts">
const { public: { bffBase } } = useRuntimeConfig()
const { user, fetchUser, login, logout } = useAuth()

interface Vehicle { id: string; hubId: string; category: string; registrationPlate: string; status: string }
interface Availability { hubId: string; category: string; ledgerId: string; available: number; asOf: string }
interface Overview { vehicleCount: number; vehicles: Vehicle[]; availability: Availability[] }

const overview = ref<Overview | null>(null)
const error = ref<string | null>(null)
const form = reactive({ hubId: 'OSL-1', category: 'economy', registrationPlate: '' })

onMounted(fetchUser)

async function loadOverview() {
  error.value = null
  try {
    overview.value = await $fetch<Overview>(`${bffBase}/api/overview`, { credentials: 'include' })
  } catch (e: any) {
    error.value = e?.message ?? 'Request failed'
  }
}

async function registerVehicle() {
  error.value = null
  try {
    await $fetch(`${bffBase}/api/vehicles`, {
      method: 'POST',
      credentials: 'include',
      body: { ...form },
    })
    form.registrationPlate = ''
    await loadOverview()
  } catch (e: any) {
    error.value = e?.message ?? 'Request failed'
  }
}
</script>

<template>
  <div class="space-y-6">
    <UCard v-if="!user">
      <template #header>
        <h2 class="font-semibold">Sign in</h2>
      </template>
      <p class="text-sm text-gray-500 mb-4">
        Authenticate through the BFF (OpenID Connect). The dev seed user is pre-filled on the login page.
      </p>
      <UButton icon="i-lucide-log-in" @click="login">Sign in</UButton>
    </UCard>

    <template v-else>
      <UCard>
        <template #header>
          <div class="flex items-center justify-between">
            <div>
              <h2 class="font-semibold">{{ user.name }}</h2>
              <p class="text-sm text-gray-500">{{ user.email }} · roles: {{ user.roles?.join(', ') || '—' }}</p>
            </div>
            <UButton color="neutral" variant="subtle" icon="i-lucide-log-out" @click="logout">Sign out</UButton>
          </div>
        </template>

        <div class="flex gap-3 items-end flex-wrap">
          <UFormField label="Hub"><UInput v-model="form.hubId" /></UFormField>
          <UFormField label="Category"><UInput v-model="form.category" /></UFormField>
          <UFormField label="Plate"><UInput v-model="form.registrationPlate" placeholder="EK 12345" /></UFormField>
          <UButton icon="i-lucide-plus" :disabled="!form.registrationPlate" @click="registerVehicle">
            Register vehicle
          </UButton>
          <UButton color="neutral" variant="subtle" icon="i-lucide-refresh-cw" @click="loadOverview">
            Load overview
          </UButton>
        </div>
      </UCard>

      <UAlert v-if="error" color="error" :title="error" icon="i-lucide-triangle-alert" />

      <UCard v-if="overview">
        <template #header>
          <h2 class="font-semibold">Fleet overview ({{ overview.vehicleCount }} vehicles)</h2>
        </template>
        <p class="text-xs text-gray-500 mb-3">
          One request fans out: BFF → Fleet (vehicles) → FleetCapacity (availability), token relayed, one request id end-to-end.
        </p>

        <h3 class="text-sm font-medium mt-2 mb-1">Capacity (available now)</h3>
        <ul class="text-sm mb-4">
          <li v-for="a in overview.availability" :key="a.ledgerId">
            {{ a.hubId }} / {{ a.category }}: <strong>{{ a.available }}</strong> available
          </li>
          <li v-if="!overview.availability.length" class="text-gray-500">No ledgers yet.</li>
        </ul>

        <h3 class="text-sm font-medium mt-2 mb-1">Vehicles</h3>
        <ul class="text-sm">
          <li v-for="v in overview.vehicles" :key="v.id">
            {{ v.registrationPlate }} — {{ v.hubId }} / {{ v.category }} ({{ v.status }})
          </li>
          <li v-if="!overview.vehicles.length" class="text-gray-500">None registered yet.</li>
        </ul>
      </UCard>
    </template>
  </div>
</template>
