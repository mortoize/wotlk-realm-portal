import {readdir,readFile} from 'node:fs/promises';
import assert from 'node:assert/strict';
const directory='src/RealmPortal.Web/Localization';
const files=(await readdir(directory)).filter(f=>f.endsWith('.json'));
const catalogs=await Promise.all(files.map(async f=>JSON.parse(await readFile(`${directory}/${f}`,'utf8'))));
const baseline=catalogs.find(c=>c.code==='en');assert(baseline,'English fallback catalog is required');
const keys=Object.keys(baseline.text).sort();const placeholders=s=>(s.match(/\{\d+(?:[^}]*)?\}/g)||[]).sort();
for(const catalog of catalogs){
 assert.deepEqual(Object.keys(catalog.text).sort(),keys,`${catalog.code}: catalog keys differ`);
 assert(catalog.code&&catalog.culture&&catalog.name,`${catalog.code}: missing metadata`);
 for(const key of keys){assert(catalog.text[key].trim(),`${catalog.code}: empty ${key}`);assert.deepEqual(placeholders(catalog.text[key]),placeholders(baseline.text[key]),`${catalog.code}: placeholders in ${key}`);}
}
console.log(`${catalogs.length} language catalogs: ${keys.length} keys each; placeholders match.`);

const gameTerms=(await readFile(`${directory}/game-terms.txt`,'utf8')).split(/\r?\n/).filter(Boolean);
const hu=catalogs.find(c=>c.code==='hu');
for(const term of gameTerms)if(term in hu.text)assert.equal(hu.text[term],term,`WoW terminology must remain English: ${term}`);
console.log(`${gameTerms.length} protected WoW terms checked.`);

assert.equal(hu.text['Kaszt'],'Class','The HU class label must remain Class');
assert.equal(hu.text['Statisztikák'],'Stats','The HU stat label must remain Stats');

assert.equal(hu.text['Achievementpont'],'Achievement Points','The HU achievement metric must remain English');
assert.equal(hu.text['Tárgyszint: {0}'],'Item Level: {0}','The HU item field must remain English');
assert.equal(hu.text['Szükséges szint: {0}'],'Requires Level: {0}','The HU item level requirement must remain English');

for(const [key,value] of Object.entries({Frakció:"Faction",Szint:"Level",Specializáció:"Spec",Szakmák:"Professions",Achievementek:"Achievements",Felszerelés:"Equipment"}))assert.equal(hu.text[key],value,`HU game label must remain English: ${key}`);

for(const c of catalogs)for(const [key,value] of Object.entries({"Fajváltási jelző":"Race Change","Frakcióváltási jelző":"Faction Change","Fajváltás":"Race Change","Frakcióváltás":"Faction Change"}))assert.equal(c.text[key],value,`${c.code}: canonical game action ${key}`);
