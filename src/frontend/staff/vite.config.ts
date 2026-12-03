import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// The staff console talks to the Api host (cookie auth). In dev, /api is proxied to it (override the target
// with VITE_API_TARGET). The staff auth cookie is Secure+__Host-, so the dev Api must be served over HTTPS
// (or the cookie's Secure policy relaxed for local dev) for a live login.
export default defineConfig(() => ({
  // Served under a sub-path in production (e.g. /console/). Set VITE_BASE at build time.
  base: process.env.VITE_BASE ?? "/",
  plugins: [react()],
  server: {
    port: 5174,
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
