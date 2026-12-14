// MPQ reader helpers: MIT, Axel Cocat; see LICENSE. Game files are never distributed.
import {mkdir,writeFile,rename} from 'node:fs/promises';
import {resolve,dirname,sep} from 'node:path';
import {createHash} from 'node:crypto';
import {MpqArchive} from './Archive.js';
import {archiveChain} from './chain.js';

const args=process.argv.slice(2);
function value(key,fallback){const i=args.indexOf(key);return i<0?fallback:args[i+1];}
const client=resolve(value('--client','')),output=resolve(value('--output','media/client'));
const comparable=p=>process.platform==='win32'?p.toLowerCase():p;
if(!args.includes('--client')||comparable(output)===comparable(client)||comparable(output).startsWith(comparable(client)+sep))throw Error('Use --client <own-client> and a separate --output directory.');
const locale=value('--locale','enUS');
const chain=await archiveChain(resolve(client,'Data'),locale);
if(!chain.length)throw Error('No MPQ archives found in the selected client.');
const archives=[],index=new Map();
function pathKey(name){const key=name.replaceAll('\\','/').toLowerCase();if(key.startsWith('/')||key.includes(':')||key.split('/').some(s=>s==='.'||s==='..'||s.includes('\0')))throw Error('Unsafe archive path');return key;}
try{
 for(const entry of chain){const archive=await MpqArchive.open(entry.path);archives.push(archive);for(const file of await archive.listFiles()){const path=pathKey(file.name);if(!index.has(path))index.set(path,{...file,path,archive});}}
 const allowed=/\.(dbc|m2|skin|anim|blp)$/i;
 const selected=[...index.values()].filter(f=>!f.deleted&&allowed.test(f.path)&&/^(dbfilesclient\/|character\/|item\/|interface\/icons\/|textures\/)/.test(f.path));
 const summary={archives:chain.length,files:selected.length,bytes:selected.reduce((n,f)=>n+f.size,0)};
 console.log(JSON.stringify({planned:summary}));
 if(!args.includes('--plan')){
  await mkdir(output,{recursive:true});let cursor=0,done=0,bytes=0;const queued=new Set(selected.map(f=>f.path)),records=[],skipped=[];
  function dependency(path){const file=index.get(path);if(file&&!file.deleted&&!queued.has(path)){queued.add(path);selected.push(file);}}
  const worker=async()=>{while(cursor<selected.length){const file=selected[cursor++];try{
   const data=await file.archive.read(file.name);if(!data)throw Error('Archive file unavailable');
   if(file.path.endsWith('.m2'))for(const match of data.toString('latin1').matchAll(/[A-Za-z0-9_ .\\/-]{3,}\.(?:blp|m2)/gi))dependency(pathKey(match[0].trim()));
   const target=resolve(output,...file.path.split('/'));if(!target.toLowerCase().startsWith(output.toLowerCase()+sep))throw Error('Output path escaped media root');
   await mkdir(dirname(target),{recursive:true});await writeFile(target+'.partial',data);await rename(target+'.partial',target);
   records.push({path:file.path,bytes:data.length,sha256:createHash('sha256').update(data).digest('hex')});bytes+=data.length;done++;
   if(done%2000===0)console.log(JSON.stringify({written:done,bytes}));
  }catch(error){skipped.push({path:file.path,error:error.message});}}};
  await Promise.all(Array.from({length:8},worker));records.sort((a,b)=>a.path.localeCompare(b.path));
  const manifest={profile:'3.3.5a-hd',locale,createdAt:new Date().toISOString(),archives:chain.map(e=>e.fileName),files:records,skipped,bytes};
  await writeFile(resolve(output,'media-manifest.json'),JSON.stringify(manifest));
  console.log(JSON.stringify({written:done,bytes,skipped:skipped.length,manifest:resolve(output,'media-manifest.json')}));
 }
}finally{await Promise.all(archives.map(a=>a.close()));}
