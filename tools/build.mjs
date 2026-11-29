import {readFile,writeFile,mkdir} from 'node:fs/promises';
import {defaults,files,zip} from '../src/theme.mjs';
const fluent=await readFile(new URL('../vendor/Fluent-2.1.2.0.axaml',import.meta.url),'utf8'),license=await readFile(new URL('../LICENSE',import.meta.url),'utf8');
for(const edition of ['portable','native']){const f=files({...defaults,edition},fluent,license),dir=`dist/liquid-glass-${edition}`;await mkdir(dir,{recursive:true});for(const[k,v]of Object.entries(f))await writeFile(`${dir}/${k}`,v);await writeFile(`${dir}.zip`,zip(f));}
const engine=(await readFile('src/theme.mjs','utf8')).replaceAll('export ','');
const html=(await readFile('src/studio.html','utf8')).replace('/*ENGINE*/',()=>engine).replace('/*FLUENT*/',()=>JSON.stringify(fluent).replaceAll('<','\\u003c')).replace('/*LICENSE*/',()=>JSON.stringify(license).replaceAll('<','\\u003c'));
await writeFile('dist/参数工作台.html',html);console.log('Built both themes and offline parameter studio.');
