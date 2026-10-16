const { chromium } = require('C:/Users/Test/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const { pathToFileURL } = require('node:url');
(async () => {
  const browser = await chromium.launch({channel:'msedge',headless:true});
  const page = await browser.newPage({viewport:{width:1120,height:980},deviceScaleFactor:1});
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(pathToFileURL(__dirname+'/Preview.html').href);
  const f=page.frameLocator('iframe');await f.locator('#coast-hud-designs').waitFor();
  await page.waitForTimeout(600);
  console.log(JSON.stringify(await f.locator('#coast-hud-designs').evaluate(el=>({
    buttons:[...el.querySelectorAll('.viz-carousel>button,.viz-carousel select,.viz-carousel nav button')].map(x=>({tag:x.tagName,label:x.getAttribute('aria-label'),text:x.textContent})),
    carousel:el.querySelector('.viz-carousel').innerHTML.slice(-3500),
    icons:el.querySelectorAll('svg[data-lucide]').length,
    width:el.getBoundingClientRect().width,
    icon:[...el.querySelectorAll('[data-design="breeze"] .action svg')].map(x=>({width:getComputedStyle(x).width,height:getComputedStyle(x).height,rect:x.getBoundingClientRect().width,style:x.getAttribute('style')}))
  })),null,2));
  await f.locator('[data-variant="海风轻量"] .game-stage').screenshot({path:__dirname+'/Breeze.png'});
  console.log(JSON.stringify({errors}));await browser.close();
})().catch(e=>{console.error(e);process.exit(1);});
