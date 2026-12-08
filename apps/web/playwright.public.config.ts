import {defineConfig} from '@playwright/test';
const port=Number(process.env.PUBLIC_WEB_PORT??6023),baseURL='http://127.0.0.1:'+port;
export default defineConfig({testDir:'./tests',testMatch:['public-pages.spec.ts','home-visual.spec.ts','reconstructed-visual.spec.ts'],use:{baseURL,viewport:{width:1440,height:1024},browserName:'chromium'},webServer:{command:'npm run dev -- --hostname 127.0.0.1 --port '+port,url:baseURL,timeout:120000,reuseExistingServer:false}});
