export interface CurrentUser {
  name: string | null
  email: string | null
  roles: string[]
}

/**
 * Auth via the BFF: login redirects to the BFF's OIDC flow (cookie session),
 * and the SPA reads the current user from /bff/user. The BFF relays the access
 * token to the downstream microservices.
 */
export function useAuth() {
  const { public: { bffBase } } = useRuntimeConfig()
  const user = useState<CurrentUser | null>('current-user', () => null)
  const loading = useState<boolean>('current-user-loading', () => false)

  async function fetchUser() {
    loading.value = true
    try {
      user.value = await $fetch<CurrentUser>(`${bffBase}/bff/user`, { credentials: 'include' })
    } catch {
      user.value = null
    } finally {
      loading.value = false
    }
  }

  function login() {
    window.location.href = `${bffBase}/login?returnUrl=${encodeURIComponent(window.location.href)}`
  }

  async function logout() {
    try {
      await $fetch(`${bffBase}/logout`, { method: 'POST', credentials: 'include' })
    } finally {
      user.value = null
    }
  }

  return { user, loading, fetchUser, login, logout }
}
