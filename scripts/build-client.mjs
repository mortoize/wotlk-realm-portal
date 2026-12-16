import {build} from 'esbuild';
import {mkdir,copyFile,readFile,appendFile} from 'node:fs/promises';
await build({entryPoints:['client/viewer.js'],outfile:'client/dist/viewer.js',bundle:true,format:'esm',target:'es2022',minify:true,legalComments:'linked'});
for(const license of ['node_modules/@roboto_/wotlk-viewer-core/LICENSE','node_modules/three/LICENSE'])await appendFile('client/dist/viewer.js.LEGAL.txt','\n\n'+await readFile(license,'utf8'));
await build({entryPoints:['client/item-icons.js'],outfile:'src/RealmPortal.Web/wwwroot/js/item-icons.js',bundle:true,format:'esm',target:'es2022',minify:true,legalComments:'linked'});
await copyFile('node_modules/@roboto_/wotlk-viewer-core/LICENSE','src/RealmPortal.Web/wwwroot/js/item-icons.js.LEGAL.txt');
await mkdir('src/RealmPortal.Web/wwwroot/js',{recursive:true});
await copyFile('client/dist/viewer.js','src/RealmPortal.Web/wwwroot/js/viewer.js');
await copyFile('client/dist/viewer.js.LEGAL.txt','src/RealmPortal.Web/wwwroot/js/viewer.js.LEGAL.txt');
