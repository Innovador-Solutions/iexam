import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// The Super Admin console talks to the Api host under /api/console (its own cookie scheme, mandatory MFA).
// In dev, /api is proxied to the Api host (override the target with VITE_API_TARGET). The console cookie is
// Secure+__Host-, so the dev Api must be served over HTTPS for a live login.
export default defineConfig(() => ({
  // Served under a sub-path in production (e.g. /superadmin/). Set VITE_BASE at build time.
  base: process.env.VITE_BASE ?? "/",
  plugins: [react()],
  server: {
    port: 5175,
    proxy: {
      "/api": {
        target: process.env.VITE_API_TARGET ?? "https://localhost:7099",
        changeOrigin: true,
        secure: false,
      },
    },
  },
  build: { outDir: "dist", sourcemap: true },
}));
