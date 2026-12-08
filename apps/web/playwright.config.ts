import { defineConfig } from '@playwright/test';
const port=Number(process.env.STORYBOOK_PORT ?? 6006);
const baseURL='http://127.0.0.1:'+port;
export default defineConfig({testDir:'./tests',testIgnore:['**/public-pages.spec.ts','**/home-visual.spec.ts','**/reconstructed-visual.spec.ts'],use:{baseURL,viewport:{width:1440,height:1024},browserName:'chromium'},webServer:{command:'npx storybook dev -p '+port+' --ci --host 127.0.0.1',url:baseURL,reuseExistingServer:false,timeout:120000}});
