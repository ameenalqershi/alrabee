import {test,expect} from '@playwright/test';
test('accent button has exact design properties and keyboard focus',async({page})=>{
 await page.goto('/iframe.html?id=alrabee-primitives--accent&viewMode=story');
 const b=page.getByRole('button',{name:'قدّم الآن'});
 await expect(b).toBeVisible(); await page.evaluate(()=>document.fonts.ready);
 await expect(b).toHaveCSS('background-color','rgb(255, 152, 84)');
 await expect(b).toHaveCSS('border-radius','12px'); await expect(b).toHaveCSS('height','48px');
 await expect(b).toHaveCSS('width','300px');
 await page.keyboard.press('Tab'); await expect(b).toBeFocused();
});
test('input is editable and respects the design',async({page})=>{
 await page.goto('/iframe.html?id=alrabee-primitives--input-default&viewMode=story');
 const i=page.getByRole('textbox'); await expect(i).toBeVisible();
 await expect(i).toHaveCSS('height','54px'); await expect(i).toHaveCSS('text-align','right');
 await i.fill('مطوّر'); await expect(i).toHaveValue('مطوّر');
});
test('job card is a semantic article with exact dimensions',async({page})=>{
 await page.goto('/iframe.html?id=alrabee-primitives--card&viewMode=story');
 const c=page.getByRole('article'); await expect(c).toBeVisible();
 await expect(c).toHaveCSS('width','342px'); await expect(c).toHaveCSS('min-height','148px');
 await expect(c).toHaveCSS('border-radius','16px'); await expect(c.getByRole('link')).toHaveAttribute('href','#job-preview');
});
test('original brand asset loads and has expected geometry',async({page})=>{
 await page.goto('/iframe.html?id=alrabee-primitives--logo&viewMode=story');
 const img=page.locator('img[src="/assets/brand.svg"]'); await expect(img).toBeVisible();
 await expect(img).toHaveJSProperty('naturalWidth',44); await expect(img).toHaveCSS('width','44px');
});
test('record card preserves Figma geometry and visible data',async({page})=>{
 await page.goto('/iframe.html?id=alrabee-primitives--record&viewMode=story');
 const c=page.locator('[data-figma-component="14:167"]');
 await expect(c).toBeVisible(); await expect(c).toHaveCSS('width','342px');
 await expect(c).toHaveCSS('min-height','108px'); await expect(c).toHaveCSS('border-radius','14px');
 await expect(c.getByRole('heading')).toHaveText('اسم السجل');
 await expect(c.locator('p').last()).toHaveCSS('color','rgb(38, 114, 82)');
});
test('record row preserves desktop geometry and reflows on a narrow viewport',async({page})=>{
 await page.setViewportSize({width:1440,height:1024});
 await page.goto('/iframe.html?id=alrabee-primitives--row&viewMode=story');
 const r=page.locator('[data-figma-component="14:171"]');
 await expect(r).toBeVisible(); await expect(r).toHaveCSS('width','1060px');
 await expect(r).toHaveCSS('min-height','68px'); await expect(r).toHaveCSS('border-radius','8px');
 await page.setViewportSize({width:390,height:844});
 const bounds=await r.boundingBox(); expect(bounds).not.toBeNull();expect(bounds!.width).toBeLessThanOrEqual(390);
 await expect(r.getByRole('heading')).toHaveText('اسم السجل');
});

for (const [story,selector] of [
 ['primary','[data-figma-component="1:2"]'], ['accent','[data-figma-component="1:4"]'],
 ['input-default','[data-figma-component="1:6"]'], ['card','[data-figma-component="1:8"]'],
 ['record','[data-figma-component="14:167"]'], ['row','[data-figma-component="14:171"]'],
] as const) {
 test(`primitive ${story} remains within 320px and 768px viewport`,async({page})=>{
  for(const width of [320,768]) {
   await page.setViewportSize({width,height:844});
   await page.goto('/iframe.html?id=alrabee-primitives--'+story+'&viewMode=story');
   const element=page.locator(selector); await expect(element).toBeVisible();
   await page.evaluate(()=>document.fonts.ready);
   await expect.poll(async()=>{const b=await element.boundingBox();return !!b && b.x>=-1 && b.x+b.width<=width+1}).toBe(true);
  }
 });
}

test('Figma application and confirmation preview panel geometry',async({page})=>{
 for(const [story,node,x,y,w,h] of [['apply','1:171',370,126,700,760],['confirmation','1:198',370,180,700,480]] as const){
  await page.setViewportSize({width:1440,height:1024});
  await page.goto('/iframe.html?id=qualification-web-04-05--'+story+'&viewMode=story');
  const panel=page.locator('[data-figma-node="'+node+'"]');await expect(panel).toBeVisible();
  await page.evaluate(()=>document.fonts.ready);
  const b=await panel.boundingBox();expect(b).not.toBeNull();
  expect(Math.abs(b!.x-x)).toBeLessThanOrEqual(1);expect(Math.abs(b!.y-y)).toBeLessThanOrEqual(1);
  expect(Math.abs(b!.width-w)).toBeLessThanOrEqual(1);expect(Math.abs(b!.height-h)).toBeLessThanOrEqual(1);
  if(story==='apply')await expect(panel.locator('input')).toHaveCount(5);
  await page.setViewportSize({width:390,height:844});
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
});
