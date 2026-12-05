import { defineConfig } from "vitest/config";
import vue from "@vitejs/plugin-vue";
import vueDevTools from "vite-plugin-vue-devtools";
import path from "path";

// Backend that /api, /admin and the sign-in routes (/login, /authorize callback, /logout) are proxied to: the Flask backend by default; the Aspire AppHost
// (backend_new/apphost) sets API_PROXY_TARGET to the .NET backend.
const apiProxyTarget = process.env.API_PROXY_TARGET ?? "http://127.0.0.1:5000";

export default defineConfig({
  plugins: [vue(), vueDevTools()],
  resolve: {
    alias: {
      "@": path.resolve(import.meta.dirname, "./src"),
    },
  },
  test: {
    environment: "node",
  },
  server: {
    proxy: {
      "/api": {
        target: apiProxyTarget,
        changeOrigin: false,
      },
      "/login": {
        target: apiProxyTarget,
        changeOrigin: false,
      },
      "/authorize": {
        target: apiProxyTarget,
        changeOrigin: false,
      },
      "/logout": {
        target: apiProxyTarget,
        changeOrigin: false,
      },
      // /admin (and /admin/, with any query) redirects to /<churchId>/admin, which the backend knows; a relative
      // redirect, so the browser stays on the dev server
      "^/admin/?(\\?.*)?$": {
        target: apiProxyTarget,
        changeOrigin: false,
      },
    },
  },
  build: {
    outDir: "../backend/public",
    emptyOutDir: true,
  },
});
