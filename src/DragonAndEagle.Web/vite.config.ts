/// <reference types="vitest/config" />
import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

export default defineConfig({
  plugins: [vue()],

  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },

  build: {
    // 直接輸出到後端的 wwwroot，正式站只有一個 App Service，省掉 CORS
    outDir: '../DragonAndEagle.Api/wwwroot',
    // 絕對不能清空：wwwroot/img 放著 1,100 張下載好的攻略截圖
    emptyOutDir: false,
  },

  server: {
    proxy: {
      '/api': 'http://localhost:5231',
      // 開發時圖片也走後端，免得前端還要複製一份
      '/img': 'http://localhost:5231',
    },
  },

  test: {
    environment: 'jsdom',
    globals: true,
    include: ['src/**/*.{test,spec}.ts'],
  },
})
