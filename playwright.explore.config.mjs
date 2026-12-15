import {defineConfig} from '@playwright/test';
const managed=process.env.PORTAL_EXPLORE_MANAGED==='true';
const baseURL=process.env.PORTAL_EXPLORE_URL||(managed?'http://127.0.0.1:17812':'http://127.0.0.1:17810');
if(managed&&baseURL!=='http://127.0.0.1:17812')throw Error('Managed explorer uses only the local17812 development server.');
export default defineConfig({
 testDir:'./tests/explore',workers:1,fullyParallel:false,timeout:240000,
 outputDir:'artifacts/exploration/captures',
 reporter:[['list'],['html',{outputFolder:'artifacts/exploration/report',open:'never'}],['json',{outputFile:'artifacts/exploration/results.json'}]],
 use:{baseURL,headless:process.env.PORTAL_EXPLORE_HEADLESS==='true',trace:'off',screenshot:'only-on-failure',...(process.env.PLAYWRIGHT_CHANNEL?{channel:process.env.PLAYWRIGHT_CHANNEL}:{})},
 webServer:managed?{command:'npm run build:client && dotnet run --project src/RealmPortal.Web --no-launch-profile --urls http://127.0.0.1:17812',url:baseURL+'/health',reuseExistingServer:true,timeout:120000,env:{ASPNETCORE_ENVIRONMENT:'Development'}}:undefined,
 projects:[{name:'exploration',use:{browserName:'chromium'}}]
});
