import {test,expect} from '@playwright/test';

test('EmailFragmentReachesRealFunctionsAndInvalidLinkShowsTheDomainError',async({page})=>{
 const token='0'.repeat(64),requests=[];
 page.on('request',r=>requests.push(r.url()));
 await page.goto('/account/email#token='+token);
 await expect(page.getByRole('alert')).toHaveText('Az ellenőrző hivatkozás érvénytelen vagy lejárt.');
 await expect(page.getByText('A szolgáltatás jelenleg nem érhető el. Próbáld újra később.',{exact:true})).toHaveCount(0);
 expect(requests.every(url=>!url.includes(token))).toBe(true);
 await expect(page.getByRole('button',{name:'E-mail-cím megerősítése',exact:true})).toHaveCount(0);
});

test('ForgotPasswordFormUsesRealFunctionsWithAnEmptyToken',async({page})=>{
 await page.goto('/forgot-password');
 await page.getByLabel('WotLK account',{exact:true}).fill('MISSINGUSER');
 await page.getByRole('button',{name:'Helyreállító levél kérése',exact:true}).click();
 await expect(page.getByRole('status')).toHaveText('Ha az accounthoz tartozik ellenőrzött e-mail-cím, elküldjük a helyreállítás lépéseit.');
 await expect(page.getByRole('alert')).toHaveCount(0);
});
