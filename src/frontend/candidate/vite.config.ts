import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// The candidate client talks to the ExamApi host. In dev, requests to /exam-api are proxied to it
// (override the target with VITE_EXAM_API_TARGET); in production the SPA is served behind the same gateway,
// so the default relative base works unchanged.
export default defineConfig(() => ({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      "/exam-api": {
        target: process.env.VITE_EXAM_API_TARGET ?? "http://localhost:5100",
        changeOrigin: true,
      },
    },
  },
  build: {
    outDir: "dist",
    sourcemap: true,
  },
}));
