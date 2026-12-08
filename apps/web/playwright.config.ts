import { defineConfig } from '@playwright/test';
export default defineConfig({testDir:'./tests',use:{baseURL:'http://127.0.0.1:6006',viewport:{width:1440,height:1024},browserName:'chromium'},webServer:{command:'npm run storybook -- --ci --host 127.0.0.1',url:'http://127.0.0.1:6006',reuseExistingServer:false,timeout:120000}});
