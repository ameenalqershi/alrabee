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
