const {chromium}=require('C:/Users/Test/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright');
const {pathToFileURL}=require('node:url');
const fs=require('node:fs');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 const page=await browser.newPage({viewport:{width:1120,height:1100},deviceScaleFactor:1});
 const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto(pathToFileURL(__dirname+'/Preview.html').href);
 const f=page.frameLocator('iframe');await f.locator('#coast-hud-designs').waitFor();
 const report=[];const problems=[];
 const keys=['breeze','paper','tactical','islands','cinema'];
 for(const key of keys){
  const p=f.locator(`.coast-product[data-design="${key}"]`);await p.waitFor({state:'visible'});
  await page.waitForTimeout(80);
  for(const scene of ['combat','install','boss','escort','empty']){
   await f.locator('#coast-scene').selectOption(scene);
   const issues=await p.evaluate(p=>{
    const ui=p.querySelector('.game-ui'),r=ui.getBoundingClientRect(),bad=[];
    for(const el of p.querySelectorAll('.action,.restore,.mission,.wallet,.health,.weapon,.xp,.context,.installation,.encounter-bar,.warning')){
     if(el.hidden||el.closest('[hidden]'))continue;
     const b=el.getBoundingClientRect();if(b.width===0)continue;
     if(b.left<r.left-1||b.right>r.right+1||b.top<r.top-1||b.bottom>r.bottom+1)bad.push('outside '+el.className);
    }
    for(const el of p.querySelectorAll('.action span:not(.charge),.restore .count,.restore .inline')){
     if(el.closest('[hidden]'))continue;
     if(el.scrollWidth>el.clientWidth+1)bad.push('text overflow '+el.textContent.trim());
    }
    return bad;
   });
   if(issues.length)problems.push({key,scene,issues});
   report.push(`${key}/${scene}: bounds checked`);
   if(scene==='combat'||scene==='install')await p.locator('.game-stage').screenshot({path:__dirname+`/${key}-${scene}.png`});
  }
  for(const modal of ['pause','supply','build','revive','confirm','result','settings','reward']){
   await f.locator('#coast-modal').selectOption(modal);
   const issues=await p.locator('.battle-modal').evaluate(el=>{
    const stage=el.closest('.game-ui').getBoundingClientRect(),r=el.getBoundingClientRect(),bad=[];
    if(r.left<stage.left-1||r.top<stage.top-1||r.right>stage.right+1||r.bottom>stage.bottom+1)bad.push('modal outside game');
    for(const n of el.querySelectorAll('.modal-actions,.option,.modal-desc,.modal-title,.modal-row')){
     const b=n.getBoundingClientRect();if(b.bottom>r.bottom+1||b.left<r.left-1||b.right>r.right+1)bad.push('modal child outside '+n.className);
    }
    return bad;
   });
   if(issues.length)problems.push({key,modal,issues});
   report.push(`${key}/${modal}: popup checked`);
   if(modal==='supply')await p.locator('.game-stage').screenshot({path:__dirname+`/${key}-supply.png`});
  }
  await f.locator('#coast-modal').selectOption('none');
  await f.locator('#coast-modal').selectOption('settings');await p.locator('[data-left-fire]').check();await p.locator('[data-modal-action="close"]').first().click();
  const overlaps=await p.evaluate(p=>{const a=p.querySelector('.left-fire').getBoundingClientRect();return ['.health','.restores','.joystick'].filter(s=>{const b=p.querySelector(s).getBoundingClientRect();return Math.min(a.right,b.right)-Math.max(a.left,b.left)>1&&Math.min(a.bottom,b.bottom)-Math.max(a.top,b.top)>1;});});
  if(overlaps.length)problems.push({key,leftFireOverlaps:overlaps});
  await f.locator('#coast-modal').selectOption('settings');await p.locator('[data-left-fire]').uncheck();await p.locator('[data-modal-action="close"]').first().click();
  if(key!==keys.at(-1))await f.locator('.viz-carousel-next').click();
 }
 await f.locator('#coast-scene').selectOption('install');
 const visible=f.locator('.coast-product[data-design="cinema"]');const hold=visible.locator('[data-hold]');
 await hold.hover();await page.mouse.down();await page.waitForTimeout(170);const afterHold=await visible.locator('.ring-number').innerText();
 await page.mouse.up();await page.waitForTimeout(150);const afterRelease=await visible.locator('.ring-number').innerText();
 if(parseInt(afterHold)<=50||parseInt(afterRelease)>=parseInt(afterHold))problems.push({hold:'ring failed to advance or roll back',afterHold,afterRelease});
 await visible.locator('[data-choose]').click();const selected=await f.locator('#coast-choice').innerText();if(!selected.includes('影院留白'))problems.push({selected});
 await f.locator('#coast-modal').selectOption('settings');await visible.locator('[data-left-fire]').check();await visible.locator('[data-modal-action="close"]').first().click();
 if(await visible.locator('.left-fire').isHidden())problems.push({leftFire:'toggle failed'});
 await visible.locator('[aria-label="冲刺恢复"]').click();if(!(await visible.locator('.modal-title').innerText()).includes('冲刺'))problems.push({confirmation:'dash opens wrong offer'});
 await page.setViewportSize({width:400,height:980});await page.waitForTimeout(100);
 const overflow=await f.locator('#coast-hud-designs').evaluate(el=>document.documentElement.scrollWidth>document.documentElement.clientWidth+1);if(overflow)problems.push({narrow:'horizontal overflow'});
 fs.writeFileSync(__dirname+'/PreviewValidation.json',JSON.stringify({checks:report.length,report,afterHold,afterRelease,selected,errors,problems},null,2));
 console.log(JSON.stringify({checks:report.length,afterHold,afterRelease,errors,problems}));
 await browser.close();if(errors.length||problems.length)process.exitCode=1;
})().catch(e=>{console.error(e);process.exit(1);});
