export const schema = [
 ['transparency','透明度',0,90,35,1,'%'],
 ['gray','底色灰度',0,100,35,1,'%'],
 ['highlight','表面高光',0,1.5,.55,.05,''],
 ['edge','边缘亮度',0,1.5,.65,.05,''],
 ['border','边框宽度',0,2,1,.1,'px'],
 ['shadow','阴影强度',0,.5,.16,.01,''],
 ['radius','圆角',0,36,20,1,'px'],
 ['frost','雾化层强度',0,1,.18,.01,''],
 ['edgeDepth','边缘深度',0,12,5,.5,'px'],
 ['chromatic','边缘色偏',0,1,.12,.01,''],
 ['pointerRadius','指针光照半径',40,300,145,5,'px'],
];
export const defaults = Object.fromEntries(schema.map(([k,,, ,d])=>[k,d]));
Object.assign(defaults,{edition:'portable',mode:'glass',dark:false});
export function normalize(input={}) {
 const p={...defaults};
 for(const [k,,min,max,d,step] of schema) {
  const v=input[k];
  p[k]=typeof v==='number'&&Number.isFinite(v)?Number(Math.min(max,Math.max(min,Math.round(v/step)*step)).toFixed(4)):d;
 }
 p.edition=input.edition==='native'?'native':'portable';
 p.mode=['glass','low','solid'].includes(input.mode)?input.mode:'glass';
 p.dark=input.dark===true;
 return p;
}
const hex=n=>Math.round(Math.min(255,Math.max(0,n))).toString(16).padStart(2,'0').toUpperCase();
export const color=(tone,a=1)=>`#${hex(a*255)}${hex(tone).repeat(3)}`;
export function optics(input) {
 const p=normalize(input);return {p,alpha:p.mode==='solid'?1:(1-p.transparency/100)**2,tone:p.dark?Math.round(22+p.gray*.36):Math.round(255-p.gray*.85)};
}
export function manifest(p) {return `id: luyuan.liquidglass.${p.edition}\nname: Liquid Glass · ${p.edition==='native'?'原生':'兼容'}\nauthor: luyuan\nversion: 1.0.0.0\ndescription: Fluent 动画与可调玻璃材质。${p.edition==='native'?'需要 ClassIsland 2.1.2.0 和 Windows 原生合成后端。':'已在 ClassIsland 2.1.0.1 验证；透明叠色，不含桌面折射。'}\nverticalSafeAreaPx: 12\n`;}
function brush(t,a,h) {return `<LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%"><GradientStop Offset="0" Color="${color(Math.min(255,t+14),Math.min(1,a+.08+h*.12))}"/><GradientStop Offset="0.48" Color="${color(t,a)}"/><GradientStop Offset="1" Color="${color(t,Math.min(1,a+.04))}"/></LinearGradientBrush>`;}
export function portableTheme(input) {
 const {p,alpha,tone}=optics(input);
 return `<Styles xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:controls="using:ClassIsland.Controls" xmlns:ci="http://classisland.tech/schemas/xaml/core">
 <!-- The installed Fluent template owns every transition and animation. -->
 <StyleInclude Source="avares://ClassIsland/XamlThemes/FluentTheme/Styles.axaml"/>
 <Style Selector="controls|MainWindowLine">
  <Setter Property="Foreground" Value="${p.dark?'#FFF2F5F8':'#FF14242E'}"/>
  <Setter Property="(ci:MainWindowStylesAssist.CornerRadius)" Value="${p.radius}"/>
 </Style>
 <Style Selector="Border.line-background, Border.line-background-frame">
  <Setter Property="Opacity" Value="1"/>
  <Setter Property="IsHitTestVisible" Value="False"/>
  <Setter Property="CornerRadius" Value="${p.radius}"/>
  <Setter Property="Background">${brush(tone,alpha,p.highlight)}</Setter>
  <Setter Property="BorderThickness" Value="${p.border}"/>
  <Setter Property="BorderBrush"><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%"><GradientStop Offset="0" Color="${color(255,p.edge*.65)}"/><GradientStop Offset="0.45" Color="${color(255,p.edge*.12)}"/><GradientStop Offset="1" Color="${color(255,p.edge*.42)}"/></LinearGradientBrush></Setter>
  <Setter Property="BoxShadow" Value="0 4 10 0 ${color(0,p.shadow)}"/>
 </Style>
 <!-- Higher specificity also overrides the host custom-background style. -->
 <Style Selector="controls|MainWindowLine Border[(ci|MainWindowStylesAssist.IsCustomBackgroundColorEnabled)=True].line-background">
  <Setter Property="Background">${brush(tone,alpha,p.highlight)}</Setter>
 </Style>
 <Style Selector="controls|MainWindowLine :is(Control).l-secondary">
  <Setter Property="TextElement.Foreground" Value="${p.dark?'#FFCFD9E1':'#FF42535F'}"/>
 </Style>
</Styles>\n`;
}
export function nativeTheme(input,fluent) {
 const {p,alpha,tone}=optics(input);
 // Replace background controls only. All named template parts, bindings,
 // notification masks, transitions and animations remain the official source.
 let s=fluent.replace('xmlns:classIsland="using:ClassIsland"','xmlns:classIsland="using:ClassIsland" xmlns:cm="using:CompositionMaterial.Avalonia" xmlns:materials="using:CompositionMaterial.Avalonia.Materials"');
 s=s.replace('Source="/Controls/MainWindowLine.axaml"','Source="avares://ClassIsland/Controls/MainWindowLine.axaml"');
 const start=s.indexOf('    <Style Selector="ci|MainWindowBackgroundMaterialControl.line-background">');
 const end=s.indexOf('    <Style Selector="Border.line-background-frame">',start);
 if(start<0||end<0)throw Error('Fluent source version mismatch');
 const material=p.mode==='glass'?`<Setter Property="Material"><materials:LiquidGlassMaterial TintColor="${color(tone)}" SurfaceOpacity="${alpha}" FrostedOpacity="${p.frost}" HighlightColor="#BEFFFFFF" HighlightIntensity="${p.highlight}" EdgeIntensity="${p.edge}" EdgeDepth="${p.edgeDepth}" ChromaticAberration="${p.chromatic}" PointerGlowRadius="${p.pointerRadius}" BorderThickness="${p.border}"/></Setter>`:'';
 s=s.slice(0,start)+`<Style Selector="cm|CompositionMaterialControl.line-background">
 <Setter Property="CornerRadius" Value="${p.radius}"/>
 <Setter Property="FallbackBrush">${brush(tone,alpha,p.highlight)}</Setter>
 ${material}
 </Style>\n`+s.slice(end);
 s=s.replaceAll('ci:MainWindowBackgroundMaterialControl','cm:CompositionMaterialControl');
 // Static frame opacity is independent of the host background-opacity slider.
 const f0=s.indexOf('    <Style Selector="Border.line-background-frame">');
 const f1=s.indexOf('    <Style Selector="controls|MainWindowLine">',f0);
 s=s.slice(0,f0)+`<Style Selector="Border.line-background-frame">
 <Setter Property="Opacity" Value="1"/>
 <Setter Property="Background" Value="Transparent"/>
 <Setter Property="CornerRadius" Value="${p.radius}"/>
 <Setter Property="BorderThickness" Value="${p.border}"/>
 <Setter Property="BorderBrush" Value="${color(255,p.edge*.5)}"/>
 <Setter Property="BoxShadow" Value="0 4 10 0 ${color(0,p.shadow)}"/>
 </Style>\n`+s.slice(f1);
 s=s.replace('</Styles>',`<Style Selector="controls|MainWindowLine :is(Control).l-secondary"><Setter Property="TextElement.Foreground" Value="${p.dark?'#FFCFD9E1':'#FF42535F'}"/></Style></Styles>`);
 return s.replace('<Style Selector="controls|MainWindowLine">',`<Style Selector="controls|MainWindowLine"><Setter Property="Foreground" Value="${p.dark?'#FFF2F5F8':'#FF14242E'}"/><Setter Property="(ci:MainWindowStylesAssist.CornerRadius)" Value="${p.radius}"/>`);
}
export function files(input,fluent,license='') {
 const p=normalize(input);
 return {'manifest.yml':manifest(p),'Styles.axaml':p.edition==='native'?nativeTheme(p,fluent):portableTheme(p),'settings.json':JSON.stringify(p,null,2),'LICENSE':license,'README.txt':`Liquid Glass for ClassIsland\n将本文件夹放进 ClassIsland 数据目录 Config/Themes；在应用设置 > 主题中启用本主题，关闭其他主界面主题，然后重新启动。\n兼容版随已安装 Fluent 模板使用其动画；原生版固定官方 2.1.2.0 模板。\n原生版要求 Windows + ClassIsland 2.1.2.0 + CompositionMaterial.Avalonia。兼容版已在 macOS 2.1.0.1 验证；其他版本需要另行测试。\n透明度采用 (1-T/100)^2。参数工具导出后需重新导入并重启，并非应用内实时设置。\n不含真实背景位移折射。模糊核由系统控制，未提供无效的逐像素模糊滑块。\n`};
}
// ZIP store, UTF-8 filenames, no external dependency. CRC protects every entry.
export function zip(entries) {
 const enc=new TextEncoder(),parts=[],central=[];let offset=0;
 const crc=b=>{let c=0xffffffff;for(const v of b){c^=v;for(let j=0;j<8;j++)c=(c>>>1)^((c&1)?0xedb88320:0);}return(c^0xffffffff)>>>0;};
 const header=(n)=>new DataView(new ArrayBuffer(n));
 for(const [name,value] of Object.entries(entries)) {
  const n=enc.encode(name),b=enc.encode(value),c=crc(b),h=header(30);
  h.setUint32(0,0x04034b50,true);h.setUint16(4,20,true);h.setUint16(6,0x800,true);h.setUint16(12,0x21,true);h.setUint32(14,c,true);h.setUint32(18,b.length,true);h.setUint32(22,b.length,true);h.setUint16(26,n.length,true);
  parts.push(new Uint8Array(h.buffer),n,b);
  const z=header(46);z.setUint32(0,0x02014b50,true);z.setUint16(4,20,true);z.setUint16(6,20,true);z.setUint16(8,0x800,true);z.setUint16(14,0x21,true);z.setUint32(16,c,true);z.setUint32(20,b.length,true);z.setUint32(24,b.length,true);z.setUint16(28,n.length,true);z.setUint32(42,offset,true);central.push(new Uint8Array(z.buffer),n);offset+=30+n.length+b.length;
 }
 const size=central.reduce((n,b)=>n+b.length,0),end=header(22),count=Object.keys(entries).length;
 end.setUint32(0,0x06054b50,true);end.setUint16(8,count,true);end.setUint16(10,count,true);end.setUint32(12,size,true);end.setUint32(16,offset,true);
 const all=[...parts,...central,new Uint8Array(end.buffer)],out=new Uint8Array(offset+size+22);let pos=0;for(const b of all){out.set(b,pos);pos+=b.length;}return out;
}
