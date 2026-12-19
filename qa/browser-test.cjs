const {createRequire}=require('node:module');
const req=createRequire('C:/Users/Admin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/package.json');
const {chromium}=req('playwright');
const fs=require('node:fs');
(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true});
 const results=[];
 for(const user of ['demo_admin','test_manager','test_kitchen','test_staff01']){
  const context=await browser.newContext(); const page=await context.newPage();
  const errors=[]; page.on('pageerror',e=>errors.push(e.message));
  await page.goto('http://127.0.0.1:5092/Account/Login');
  await page.locator('[name=TenDangNhap]').fill(user);
  await page.locator('[name=MatKhau]').fill('Demo123!');
  await Promise.all([page.waitForURL(u=>!u.pathname.includes('/Login')),page.locator('button[type=submit]').click()]);
  const links=await page.locator('a[href^="/"]').evaluateAll(es=>[...new Set(es.map(e=>e.getAttribute('href')))].filter(x=>x!='/'));
  for(const link of links){const response=await page.goto('http://127.0.0.1:5092'+link); results.push({user,path:link,status:response.status(),errors:[...errors]});}
  await page.screenshot({path:`qa/${user}.png`,fullPage:true}); await context.close();
 }
 await browser.close(); fs.writeFileSync('qa/browser-results.json',JSON.stringify(results,null,2)); console.log(JSON.stringify(results,null,2));
})().catch(e=>{console.error(e);process.exit(1)});

