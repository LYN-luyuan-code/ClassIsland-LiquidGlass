import {mkdir,copyFile} from 'node:fs/promises';
// Binary entries use the platform ZIP implementation; the web ZIP generator is text-only.
import {spawnSync} from 'node:child_process';
const out='dist/LiquidGlass-设置插件';await mkdir(out,{recursive:true});
for(const file of ['LiquidGlass.Plugin.dll','LiquidGlass.Plugin.deps.json','LiquidGlass.Plugin.runtimeconfig.json','manifest.yml','README.md']) await copyFile(`plugin/LiquidGlass.Plugin/bin/Release/net8.0/${file}`,`${out}/${file}`);
await copyFile('LICENSE',`${out}/LICENSE`);
const result=spawnSync(process.platform==='win32'?'python':'python3',['-c',`import zipfile,pathlib
root=pathlib.Path('dist/LiquidGlass-设置插件')
with zipfile.ZipFile('dist/LiquidGlass-设置插件.cipx','w',zipfile.ZIP_DEFLATED) as z:
 for p in sorted(root.iterdir()):z.write(p,p.name)
`],{stdio:'inherit'});
if(result.status!==0)process.exit(result.status??1);
console.log('Packaged dist/LiquidGlass-设置插件.cipx');
await copyFile('dist/LiquidGlass-设置插件.cipx','dist/LiquidGlass-Windows-光学版.cipx');
await copyFile('dist/LiquidGlass-设置插件.cipx','dist/LiquidGlass-Windows-材质预览版-1.5.4.cipx');
