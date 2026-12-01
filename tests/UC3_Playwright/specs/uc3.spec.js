const { test, expect } = require('@playwright/test');
const { execFileSync } = require('node:child_process');
const path = require('node:path');
const script = path.resolve(__dirname, '../Db-UC3E2E.ps1');
const password = process.env.UC3_E2E_PASSWORD;
const endpoints = ['Shipper/StartDelivery', 'Shipper/ConfirmDelivered', 'Shipper/ReportFailed', 'Shipper/SaveNote', 'Shipper/DiscardNote', 'Admin/AssignShipper'];
function db(mode, args = []) {
  const result = execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', script, '-Mode', mode, ...args.map(String)], { encoding: 'utf8', timeout: 125000, windowsHide: true, maxBuffer: 4 * 1024 * 1024 });
  return JSON.parse(result.replace(/^\uFEFF/, '').trim());
}
function fixture(scenario, method='COD', owner='None') { const f=db('New',['-Scenario',scenario,'-Method',method,'-Owner',owner]); console.log(`Fixture ${scenario}: ${f.OrderCode} (${f.OrderId})`); return f; }
function read(f) { return db('Read',['-OrderId',f.OrderId]); }
async function evidence(name, f) { const snapshot=read(f); await test.info().attach(name,{body:JSON.stringify(snapshot,null,2),contentType:'application/json'}); return snapshot; }


async function login(page, role) {
  const log = message =>
    console.log(`[LOGIN:${role}] ${message}`);

  log('1. Clearing cookies');
  await page.context().clearCookies();

  log('2. Opening login page');
  await page.goto('/Account/Login?lang=EN');

  log('3. Login page loaded');
  await page.locator('#loginName').fill('uc3.' + role);

  log('4. Filling password');
  await page.locator('#password').fill(password);

  log('5. Clicking Sign in');
  await page.getByRole('button', {
    name: 'Sign in',
    exact: true
  }).click();

  log('6. Current URL: ' + page.url());

  log('7. Checking redirect URL');

  await expect(page).toHaveURL(
    role === 'admin'
      ? /\/Admin\/Shippers/
      : /\/Shipper\/Deliveries/
  );

  log('8. Redirect URL PASS');

  log('9. Checking dashboard metrics');

  await expect(
    page.locator('.uc3-metrics')
  ).toBeVisible();

  log('10. Dashboard metrics PASS');

  log('11. Checking sidebar account');

  const sidebars = page.locator('.sb-sidebar-footer');
  const expectedAccount = 'UC3 ' + role;

  // Desktop and mobile layouts may render separate sidebar footers.
  // Verify every rendered footer instead of requiring exactly one.
  await expect(sidebars).not.toHaveCount(0, { timeout: 5000 });
  const sidebarCount = await sidebars.count();

  console.log('[DEBUG] Sidebar count:', sidebarCount);
  console.log('[DEBUG] Visible sidebar count:', await page.locator('.sb-sidebar-footer:visible').count());
  console.log('[DEBUG] Actual sidebar text:', JSON.stringify(await sidebars.allTextContents()));
  console.log('[DEBUG] Expected account:', expectedAccount);

  await expect(sidebars).toContainText(
    Array(sidebarCount).fill(expectedAccount),
    { timeout: 5000, ignoreCase: true }
  );

  log('12. LOGIN PASS');
}

async function go(page, route) { const res=await page.goto(route+'?lang=EN'); expect(res.status()).toBe(200); await expect(page.locator('[data-uc3]')).toBeVisible(); }
function item(page, f) { return page.locator('[data-uc3-item]').filter({has:page.getByRole('heading',{name:f.OrderCode,exact:true})}); }
async function findOrder(page,f) { await page.locator('[data-uc3-search]').fill(f.OrderCode); const card=item(page,f); await expect(card).toBeVisible(); return card; }
async function status(card,value) { await expect(card.locator('[data-state]')).toHaveAttribute('data-state',value); }
async function submit(page, button, dialog=false) {
  if (dialog) page.once('dialog',d=>d.accept());
  await Promise.all([page.waitForEvent('framenavigated',{predicate:fr=>fr===page.mainFrame()}),button.click()]);
}
async function alert(page, kind, message) { await expect(page.locator('.alert-'+kind)).toContainText(message); }
async function assign(page,f,shipper) {
  await login(page,'admin'); const card=await findOrder(page,f);
  await card.locator('select[name="shipperId"]').selectOption(String(shipper));
  await submit(page,card.getByRole('button',{name:'Assign Shipper',exact:true}));
  await alert(page,'success','Shipper assigned.');
  const row=await evidence('assigned-'+f.OrderCode,f);
  expect(row.Status).toBe('READY'); expect(row.ShipperId).toBe(shipper);
}
async function start(page,f) { await go(page,'/Shipper/Deliveries'); let card=await findOrder(page,f); await status(card,'READY'); await submit(page,card.getByRole('button',{name:'Start Delivery',exact:true})); await alert(page,'success','Saved successfully.'); card=await findOrder(page,f); await status(card,'OUT_FOR_DELIVERY'); return card; }
async function token(page) {
  const fields = page.locator(
    'form[action*="/Account/Logout"] input[name="__RequestVerificationToken"]'
  );

  console.log('[DEBUG] CSRF token count:', await fields.count());

  const field = fields.first();

  await expect(field).toBeAttached({
    timeout: 5000
  });

  const value = await field.inputValue({
    timeout: 5000
  });

  expect(value.trim().length).toBeGreaterThan(0);

  console.log('[DEBUG] CSRF token retrieved successfully');

  return value;
}
async function post(page,endpoint,form,withToken=true) {
  const body={}; for(const [k,v] of Object.entries(form)) body[k]=String(v);
  if(withToken) body.__RequestVerificationToken=await token(page);
  const res=await page.request.post('/'+endpoint+'?lang=EN',{form:body});
  return {status:res.status(),url:res.url(),html:await res.text()};
}
function refused(result, message) { expect(result.status).toBe(200); expect(result.url).toMatch(/\/Shipper\/(Deliveries|Notes)\?lang=EN/); expect(result.html).toContain('alert-danger'); if(message) expect(result.html).toContain(message); }
async function newNote(page,f,text) {
  await go(page,'/Shipper/Notes'); await page.locator('#newOrder').selectOption(String(f.OrderId));
  await page.locator('#newContent').fill(text);
  await submit(page,page.getByRole('button',{name:'Save Draft',exact:true})); await alert(page,'success','Saved successfully.');
  const row=read(f); const n=row.Notes.find(n=>n.Content===text && n.NoteStatus==='DRAFT'); expect(n).toBeDefined();
  return n.NoteId;
}
async function noteCard(page,id) { const card=page.locator('[data-uc3-item]').filter({has:page.locator('.uc3-note-id',{hasText:new RegExp('^#'+id+'$')})}); await expect(card).toHaveCount(1); const key=(await card.getAttribute('data-search')).split(' ').slice(0,2).join(' '); await page.locator('[data-uc3-search]').fill(key); await expect(card).toBeVisible(); return card; }


test(
  'E2E-01 login admin, shipper and invalid password (SEC)',
  async ({ page }) => {
    console.log('\n=== E2E-01 START ===');

    console.log('[1/4] Testing invalid password');

    await page.goto('/Account/Login?lang=EN');

    await page.locator('#loginName').fill('uc3.admin');

    await page.locator('#password')
      .fill('invalid-demo-password');

    await page.getByRole('button', {
      name: 'Sign in',
      exact: true
    }).click();

    await expect(
      page.getByText('Invalid login or password.')
    ).toBeVisible();

    console.log('PASS: Invalid password rejected');

    console.log('\n[2/4] Testing Admin login');
    await login(page, 'admin');
    console.log('PASS: Admin login');

    console.log('\n[3/4] Testing Shipper 1 login');
    await login(page, 'shipper1');
    console.log('PASS: Shipper 1 login');

    console.log('\n[4/4] Testing Shipper 2 login');
    await login(page, 'shipper2');
    console.log('PASS: Shipper 2 login');

    console.log('\n=== E2E-01 COMPLETED ===');
  }
);

test('E2E-02 guest GET and all six guest POST requests (SEC-03/06-11)', async ({request})=>{
  const get=await request.get('/Shipper/Notes',{maxRedirects:0}); expect(get.status()).toBe(302); expect(get.headers().location).toContain('/Account/Login?ReturnUrl=');
  for(const e of endpoints){const res=await request.post('/'+e,{form:{orderId:'-1',shipperId:'-1',noteId:'-1'},maxRedirects:0}); expect(res.status(),e).toBe(302); expect(res.headers().location,e).toContain('/Account/Login?ReturnUrl=');}
});
test('E2E-03 role access GET/POST and custom 403 (SEC-01/02/13)', async ({page})=>{
  await login(page,'shipper1'); let r=await post(page,'Admin/AssignShipper',{orderId:-1,shipperId:-1}); expect(r.status).toBe(403);
  let nav=await page.goto('/Admin/Shippers'); expect(nav.status()).toBe(403); await expect(page.getByRole('heading',{name:'Access denied',exact:true})).toBeVisible();
  await login(page,'admin'); for(const e of endpoints.filter(e=>e.startsWith('Shipper/'))){r=await post(page,e,{orderId:-1,noteId:-1}); expect(r.status,e).toBe(403);}
  nav=await page.goto('/Shipper/Deliveries'); expect(nav.status()).toBe(403); await expect(page.getByRole('heading',{name:'Access denied',exact:true})).toBeVisible();
});
test('E2E-04 assign, pickup and COD completion incl. invalid transitions (FR20-24/26 BR14/15)', async ({page})=>{
  const f=fixture('cod'); expect(f.Status).toBe('READY'); expect(f.ShipperId).toBeNull(); await assign(page,f,f.Shipper1); await login(page,'shipper1');
  let card=await findOrder(page,f); await status(card,'READY');
  const ready=read(f); refused(await post(page,'Shipper/ConfirmDelivered',{orderId:f.OrderId,codCollected:true}),'Invalid order state transition'); expect(read(f)).toEqual(ready);
  card=await start(page,f); const moving=read(f); expect(moving.Status).toBe('OUT_FOR_DELIVERY');
  refused(await post(page,'Shipper/StartDelivery',{orderId:f.OrderId}),'Invalid order state transition'); expect(read(f)).toEqual(moving);
  await go(page,'/Shipper/Deliveries'); card=await findOrder(page,f);
  await expect(card.locator('input[name="codCollected"]')).not.toBeChecked(); await submit(page,card.getByRole('button',{name:'Confirm Delivered'}),true); await alert(page,'danger','COD cash collection must be confirmed'); expect(read(f)).toEqual(moving);
  card=await findOrder(page,f); await card.locator('input[name="codCollected"]').check(); await submit(page,card.getByRole('button',{name:'Confirm Delivered'}),true); await alert(page,'success','Saved successfully.');
  await expect(item(page,f)).toHaveCount(0); const done=await evidence('cod-delivered',f); expect(done.Status).toBe('DELIVERED'); expect(done.PaymentStatus).toBe('PAID'); expect(done.CashCount).toBe(1); expect(done.CashConfirmed).toBe(1); expect(done.History.filter(h=>h.ToStatus==='OUT_FOR_DELIVERY')).toHaveLength(1);
  refused(await post(page,'Shipper/ReportFailed',{orderId:f.OrderId,reason:'terminal test'}),'Invalid order state transition'); expect(read(f)).toEqual(done);
  await go(page,'/Shipper/History'); card=await findOrder(page,f); await status(card,'DELIVERED'); await card.locator('summary').click(); await expect(card.locator('tbody tr')).toHaveCount(6);
});
test('E2E-05 failed COD, reason, no collection (FR25/27)', async ({page})=>{
  const f=fixture('failed-cod','COD','One'); await login(page,'shipper1'); const card=await start(page,f);
  await card.locator('summary').click(); await card.locator('textarea[name="reason"]').fill('E2E customer unreachable COD'); await submit(page,card.getByRole('button',{name:'Report Failed',exact:true}),true); await alert(page,'success','Saved successfully.');
  const done=await evidence('failed-cod',f); expect(done.Status).toBe('FAILED'); expect(done.PaymentStatus).toBe('PENDING'); expect(done.CashCount).toBe(0); expect(done.History.at(-1).Reason).toContain('E2E customer unreachable COD');
  await go(page,'/Shipper/History'); await status(await findOrder(page,f),'FAILED');
});
test('E2E-06 online failed delivery and Admin REVIEW (FR25 A-02)', async ({page})=>{
  const f=fixture('failed-online','MOMO','One'); expect(f.PaymentStatus).toBe('PAID'); await login(page,'shipper1'); const card=await start(page,f);
  await expect(card.locator('input[name="codCollected"]')).toHaveCount(0); await card.locator('summary').click(); await card.locator('textarea[name="reason"]').fill('E2E online failure'); await submit(page,card.getByRole('button',{name:'Report Failed',exact:true}),true); await alert(page,'success','Saved successfully.');
  const done=await evidence('online-review',f); expect(done.Status).toBe('FAILED'); expect(done.PaymentStatus).toBe('REVIEW'); expect(done.RefundedAt).toBeNull(); expect(done.CashCount).toBe(0);
  await login(page,'admin'); const review=await findOrder(page,f); await status(review,'FAILED'); await expect(review).toContainText('Review'); await expect(review).toContainText('E2E online failure');
});
test('E2E-07 notes Create Read Update Delete and finalize (FR28 A-03)', async ({page})=>{
  const f=fixture('notes','COD','One'); await login(page,'shipper1'); await start(page,f);
  const id=await newNote(page,f,'E2E original note'); let card=await noteCard(page,id); await expect(card.locator('textarea')).toHaveValue('E2E original note');
  await card.locator('textarea').fill('E2E edited same note'); await submit(page,card.getByRole('button',{name:'Update Draft'})); await alert(page,'success','Saved successfully.');
  let row=await evidence('same-note-id',f); expect(row.Notes).toHaveLength(1); expect(row.Notes[0]).toMatchObject({NoteId:id,Content:'E2E edited same note',NoteStatus:'DRAFT'});
  const discard=await newNote(page,f,'E2E discard note'); card=await noteCard(page,discard); await submit(page,card.getByRole('button',{name:'Discard Draft'}),true); await alert(page,'success','Saved successfully.'); expect(read(f).Notes.find(n=>n.NoteId===discard).NoteStatus).toBe('DISCARDED'); await expect(page.locator('.uc3-note-id').filter({hasText:new RegExp('^#'+discard+'$')})).toHaveCount(0);
  await go(page,'/Shipper/Deliveries'); card=await findOrder(page,f); await card.locator('input[name="codCollected"]').check(); await submit(page,card.getByRole('button',{name:'Confirm Delivered'}),true); await alert(page,'success','Saved successfully.');
  row=await evidence('finalized-note',f); expect(row.Status).toBe('DELIVERED'); expect(row.Notes.find(n=>n.NoteId===id)).toMatchObject({Content:'E2E edited same note',NoteStatus:'FINALIZED'});
  await go(page,'/Shipper/Notes'); card=await noteCard(page,id); await expect(card.locator('[data-state]')).toHaveAttribute('data-state','FINALIZED'); await expect(card).toContainText('Read only'); await expect(card.getByRole('button')).toHaveCount(0);
  refused(await post(page,'Shipper/SaveNote',{orderId:f.OrderId,noteId:id,content:'forbidden change'})); expect(read(f)).toEqual(row);
  refused(await post(page,'Shipper/DiscardNote',{noteId:id})); expect(read(f)).toEqual(row);
});
test('E2E-08 ownership on all five shipper POST actions and CSRF (SEC-12/14)', async ({page})=>{
  const f=fixture('ownership','COD','Two'); await login(page,'shipper2'); const id=await newNote(page,f,'E2E owner only'); const before=await evidence('ownership-ready',f);
  const csrf=await post(page,'Shipper/StartDelivery',{orderId:f.OrderId},false); expect(csrf.status).toBe(400); expect(read(f)).toEqual(before);
  await login(page,'shipper1'); await page.locator('[data-uc3-search]').fill(f.OrderCode); await expect(item(page,f)).toHaveCount(0);
  refused(await post(page,'Shipper/StartDelivery',{orderId:f.OrderId}),'Order not assigned to this shipper'); expect(read(f)).toEqual(before);
  refused(await post(page,'Shipper/SaveNote',{orderId:f.OrderId,content:'unauthorized create'})); expect(read(f)).toEqual(before);
  refused(await post(page,'Shipper/SaveNote',{orderId:f.OrderId,noteId:id,content:'unauthorized edit'})); expect(read(f)).toEqual(before);
  refused(await post(page,'Shipper/DiscardNote',{noteId:id})); expect(read(f)).toEqual(before);
  await go(page,'/Shipper/Notes'); await page.locator('[data-uc3-search]').fill(f.OrderCode); await expect(page.locator('[data-uc3-item]:visible')).toHaveCount(0);
  await login(page,'shipper2'); await start(page,f); const active=read(f); expect(active.Status).toBe('OUT_FOR_DELIVERY');
  await login(page,'shipper1'); refused(await post(page,'Shipper/ConfirmDelivered',{orderId:f.OrderId,codCollected:true}),'Order not assigned to this shipper'); expect(read(f)).toEqual(active);
  refused(await post(page,'Shipper/ReportFailed',{orderId:f.OrderId,reason:'unauthorized failure'}),'Order not assigned to this shipper'); expect(read(f)).toEqual(active);
  await login(page,'shipper2'); await go(page,'/Shipper/Deliveries'); const card=await findOrder(page,f); await card.locator('input[name="codCollected"]').check(); await submit(page,card.getByRole('button',{name:'Confirm Delivered'}),true); await alert(page,'success','Saved successfully.'); const done=await evidence('ownership-owner-completed',f); expect(done.Status).toBe('DELIVERED'); expect(done.ShipperId).toBe(f.Shipper2);
});
test('E2E-09 history search, status filter, pagination and EN/VI (FR27 NFR usability)', async ({page})=>{
  db('History',['-Scenario','history-fill']); await login(page,'shipper1'); await go(page,'/Shipper/History');
  const items=page.locator('[data-uc3-item]'); const total=await items.count(); expect(total).toBeGreaterThanOrEqual(7); await expect(page.locator('[data-uc3-count]')).toHaveText(String(total));
  await expect(page.locator('[data-uc3-item]:visible')).toHaveCount(6); const first=await page.locator('[data-uc3-item]:visible h2').first().innerText(); await page.locator('[data-uc3-next]').click(); await expect(page.locator('[data-uc3-page]')).toHaveText(`2 / ${Math.ceil(total/6)}`); await expect(page.locator('[data-uc3-item]:visible h2').first()).not.toHaveText(first);
  await page.locator('[data-uc3-prev]').click(); await expect(page.locator('[data-uc3-item]:visible h2').first()).toHaveText(first);
  await page.locator('[data-uc3-search]').fill(first); await expect(page.locator('[data-uc3-item]:visible')).toHaveCount(1);
  await page.locator('[data-uc3-search]').fill('NO-E2E-ORDER-FOUND-XYZ'); await expect(page.locator('[data-uc3-empty]')).toBeVisible(); await expect(page.locator('[data-uc3-item]:visible')).toHaveCount(0);
  await page.locator('[data-uc3-search]').fill(''); await page.locator('[data-uc3-filter]').selectOption('DELIVERED'); const delivered=await page.locator('[data-uc3-item][data-status="DELIVERED"]').count(); await expect(page.locator('[data-uc3-count]')).toHaveText(String(delivered)); await expect(page.locator('[data-uc3-item][data-status="FAILED"]:visible')).toHaveCount(0);
  await page.locator('[data-uc3-filter]').selectOption('FAILED'); const failed=await page.locator('[data-uc3-item][data-status="FAILED"]').count(); await expect(page.locator('[data-uc3-count]')).toHaveText(String(failed)); await expect(page.locator('[data-uc3-item][data-status="DELIVERED"]:visible')).toHaveCount(0);
  await page.getByText('EN → VI',{exact:true}).click(); await expect(page).toHaveURL(/lang=VI/); await expect(page.locator('.uc3-heading h1')).toHaveText('Lịch sử giao hàng'); await expect(page.locator('label[for="uc3-search"]')).toHaveText('Tìm kiếm');
  await page.getByText('VI → EN',{exact:true}).click(); await expect(page.locator('.uc3-heading h1')).toHaveText('Delivery History');
});
test('E2E-10 responsive 360px and 768px on UC3 screens (NFR usability)', async ({page})=>{
  await login(page,'shipper1');
  for(const width of [360,768]) {await page.setViewportSize({width,height:900}); for(const route of ['/Shipper/Deliveries','/Shipper/Notes','/Shipper/History']){await go(page,route); await expect(page.locator('.uc3-heading h1')).toBeVisible(); const sizes=await page.evaluate(()=>({viewport:document.documentElement.clientWidth,scroll:document.documentElement.scrollWidth})); expect(sizes.scroll,`${route} @ ${width}px horizontal overflow`).toBeLessThanOrEqual(sizes.viewport+2); await test.info().attach(`${route.split('/').at(-1)}-${width}`,{body:await page.screenshot({fullPage:false}),contentType:'image/png'});}}
  await login(page,'admin'); for(const width of [360,768]) {await page.setViewportSize({width,height:900}); await go(page,'/Admin/Shippers'); const sizes=await page.evaluate(()=>({viewport:document.documentElement.clientWidth,scroll:document.documentElement.scrollWidth})); expect(sizes.scroll,`Admin @ ${width}px horizontal overflow`).toBeLessThanOrEqual(sizes.viewport+2);}
});
test('E2E-11 online success does not require COD and payment stays PAID (FR23)', async ({page})=>{
  const f=fixture('online-success','MOMO','Two'); expect(f.PaymentStatus).toBe('PAID'); await login(page,'shipper2'); const card=await start(page,f);
  await expect(card.locator('input[name="codCollected"]')).toHaveCount(0); await submit(page,card.getByRole('button',{name:'Confirm Delivered'}),true); await alert(page,'success','Saved successfully.');
  const done=await evidence('online-delivered',f); expect(done.Status).toBe('DELIVERED'); expect(done.PaymentStatus).toBe('PAID'); expect(done.CashCount).toBe(0); expect(done.RefundedAt).toBeNull();
});
test('E2E-12 cancel confirmation leaves state unchanged (UI regression)', async ({page})=>{
  const f=fixture('confirmation','COD','One'); await login(page,'shipper1'); const card=await start(page,f); const before=read(f);
  await card.locator('input[name="codCollected"]').check(); const dialogPromise=page.waitForEvent('dialog'); const click=card.getByRole('button',{name:'Confirm Delivered'}).click(); const dialog=await dialogPromise; expect(dialog.type()).toBe('confirm'); await dialog.dismiss(); await click;
  await expect(card.getByRole('button',{name:'Confirm Delivered'})).toBeEnabled(); await status(card,'OUT_FOR_DELIVERY'); expect(read(f)).toEqual(before);
  await submit(page,card.getByRole('button',{name:'Confirm Delivered'}),true); await alert(page,'success','Saved successfully.'); expect((await evidence('confirmation-delivered',f)).Status).toBe('DELIVERED');
});
