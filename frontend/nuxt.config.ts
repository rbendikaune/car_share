// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2025-01-01',
  devtools: { enabled: true },

  modules: ['@nuxt/ui'],
  css: ['~/assets/css/main.css'],

  runtimeConfig: {
    public: {
      // The BFF authenticates the SPA and relays tokens to the microservices.
      bffBase: 'https://localhost:7000',
    },
  },

  devServer: {
    host: 'localhost',
    port: 3000,
    // mkcert dev certificate (run ../init-certs.ps1 first).
    https: {
      cert: '../local/certificates/carshare-dev.pem',
      key: '../local/certificates/carshare-dev-key.pem',
    },
  },
})
