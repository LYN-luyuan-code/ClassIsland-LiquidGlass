using System.Text.Json;
using System.Xml.Linq;
using Avalonia.Media;
using LiquidGlass.Plugin;
using LiquidGlass.Plugin.Optics;
using System.Diagnostics;

var checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; Console.WriteLine("PASS: " + name); }
var settings = new GlassSettings();
var invalid = new GlassSettings { Transparency = double.NaN, Gray = 999, Radius = -1, Shadow = double.PositiveInfinity, Mode = "<bad>" }.Validated();
Check(invalid.Transparency == 35 && invalid.Gray == 100 && invalid.Radius == 0 && invalid.Shadow == .16 && invalid.Mode == "glass", "invalid input normalized");
var xml = GlassResources.Generate(settings); XDocument.Parse(xml);
Check(xml.Contains("avares://ClassIsland/XamlThemes/FluentTheme/Styles.axaml") && !xml.Contains("{{") && !xml.Contains("<Animation"), "valid theme delegates Fluent animations");
var values = GlassResources.Parse(settings);
var background = (LinearGradientBrush)values["LG.Background"]!;
Check(background.GradientStops[1].Color.ToString().Equals("#6ce1e1e1",StringComparison.OrdinalIgnoreCase), "default background matches JS engine / reference alpha");
Check(((SolidColorBrush)values["LG.Foreground"]!).Color.ToString().Equals("#ff14242e",StringComparison.OrdinalIgnoreCase), "light text pairing matches theme");
var solid = (LinearGradientBrush)GlassResources.Parse(settings with { Mode = "solid", Transparency = 90 })["LG.Background"]!;
Check(solid.GradientStops.All(x => x.Color.A == 255), "solid mode is opaque at any transparency");
var dark = (SolidColorBrush)GlassResources.Parse(settings with { Dark = true })["LG.Foreground"]!;
Check(dark.Color.R == 242 && dark.Color.G == 245 && dark.Color.B == 248, "dark text pairing matches theme");
var roundTrip = JsonSerializer.Deserialize<GlassSettings>(JsonSerializer.Serialize(settings with { Transparency = 65, Dark = true }, GlassSettings.Json), GlassSettings.Json)!;
Check(roundTrip.Transparency == 65 && roundTrip.Dark, "persisted parameters round trip");
foreach (var p in new[] { settings with {Transparency=0},settings with {Transparency=90},settings with {Gray=100,Highlight=1.5,Edge=1.5},settings with {Radius=36,Border=2,Shadow=.5,Dark=true} }) {
    var r = GlassResources.Parse(p); XDocument.Parse(GlassResources.Generate(p));
    Check(r.Count == 8, "material boundary produces all dynamic resources");
}
Console.WriteLine($"{checks} plugin checks passed");

var lens=new LensMap(240,80,1,20,10);
Check(lens.OffsetX[40*240+120]==0&&lens.OffsetY[40*240+120]==0,"lens has an unwarped center");
Check(lens.OffsetX[40*240+1]>0&&lens.OffsetX[40*240+238]<0,"convex edges sample inward on both sides");
Check(Math.Abs(lens.OffsetX[40*240+1]+lens.OffsetX[40*240+238])<1e-5,"lens is left/right symmetric");
Check(lens.Coverage[0]==0&&lens.Coverage[40*240+120]==1,"rounded lens clips its corners");
var doubleLens=new LensMap(480,160,2,20,10);
Check(Math.Abs(lens.OffsetX[40*240+2]-doubleLens.OffsetX[80*480+4]/2)<.08,"DPI changes physical offsets while preserving DIP profile");
var optical=new GlassSettings {Refraction=5,Blur=0,Dispersion=0,Saturation=1,Highlight=0,Transparency=90};
var pad=OpticalRenderer.Padding(optical,1);var sw=lens.Width+2*pad;var sh=lens.Height+2*pad;
var pattern=OpticalPreview.CreateScene(sw,sh);
var straight=OpticalRenderer.Render(pattern,sw,sh,lens,pad,optical with {Refraction=0});
var warped=OpticalRenderer.Render(pattern,sw,sh,lens,pad,optical);
var center=(40*240+120)*4;
Check(straight.AsSpan(center,4).SequenceEqual(warped.AsSpan(center,4)),"refraction does not distort central backdrop pixels");
Check(!straight.SequenceEqual(warped),"refraction changes actual sampled pixels at the edge");
Check(warped.Where((b,i)=>i%4!=3).Any(b=>b>0),"renderer returns backdrop color");
Check(Enumerable.Range(0,warped.Length/4).All(i=>warped[i*4]<=warped[i*4+3]&&warped[i*4+1]<=warped[i*4+3]&&warped[i*4+2]<=warped[i*4+3]),"corner pixels are correctly premultiplied");
var invalidOptics=(new GlassSettings {Refraction=double.NaN,LensWidth=-1,OpticalFps=100,Blur=99,Dispersion=double.PositiveInfinity}).Validated();
Check(invalidOptics.Refraction==5&&invalidOptics.LensWidth==2&&invalidOptics.OpticalFps==60&&invalidOptics.Blur==12&&invalidOptics.Dispersion==.12,"optical parameters validate nonfinite values and bounds");
Check(!GlassSettings.ApplePreset(false).OpticalEnabled&&GlassSettings.ApplePreset(true).OpticalEnabled,"preset respects explicit platform optical enablement");
if(!OperatingSystem.IsWindows()) {
    var guarded=false;try{WindowsCapture.CaptureBehind(0,0,0,10,10);}catch(PlatformNotSupportedException){guarded=true;}
    Check(guarded,"non-Windows never calls the native screen capture API");
}
var back=new BackdropWindow(101,0,0,1000,1000,true,false,false);
var own=back with {Handle=102,OwnProcess=true};
var partial=back with {Handle=103,Right=120};
var transparent=back with {Handle=104,Transparent=true};
Check(BackdropPolicy.Select(new[]{back},100,100,100,100)?.Handle==101,"remote backend selects the containing window behind ClassIsland");
Check(BackdropPolicy.Select(new[]{own,back},100,100,100,100)==null,"own-process window is never sampled or painted through");
Check(BackdropPolicy.Select(new[]{partial,back},100,100,100,100)==null,"partial occlusion falls back instead of painting an incorrect deeper window");
Check(BackdropPolicy.Select(new[]{transparent,back},100,100,100,100)==null,"transparent occlusion uses static fallback");
Check(BackdropPolicy.Select(new[]{back with {Unresponsive=true}},100,100,100,100)==null,"unresponsive ordinary windows are not confused with transparent layers");
Check(BackdropPolicy.Select(new[]{partial with {Available=false},back},100,100,100,100)?.Handle==101,"invisible or cloaked windows do not block the backdrop");
Check(BackdropPolicy.Select(new[]{back},-50,100,100,100)==null,"insufficient backdrop coverage falls back");
var untouched=new byte[64];for(var i=0;i<untouched.Length;i+=4){untouched[i]=17;untouched[i+1]=29;untouched[i+2]=43;}
Check(!BackdropPolicy.HasRenderedPixels(untouched)&&!BackdropPolicy.HasRenderedPixels(new byte[64]),"unchanged or GPU-black window frames are rejected");
var painted=Enumerable.Repeat((byte)150,64).ToArray();
Check(BackdropPolicy.HasRenderedPixels(painted)&&!BackdropPolicy.HasRenderedPixels(new byte[3]),"valid window pixels are accepted and malformed buffers rejected");
var modes=new List<uint>();
var fullFrame=BackdropPolicy.Capture(mode=>{modes.Add(mode);return painted;},()=>0);
Check(ReferenceEquals(fullFrame,painted)&&modes.SequenceEqual(new uint[]{2}),"valid full-content capture avoids a second native call");
modes.Clear();
var fallbackFrame=BackdropPolicy.Capture(mode=>{modes.Add(mode);return mode==2?untouched:painted;},()=>20);
Check(ReferenceEquals(fallbackFrame,painted)&&modes.SequenceEqual(new uint[]{2,0}),"incomplete full-content capture retries ordinary mode");
modes.Clear();var slowRejected=false;
try {BackdropPolicy.Capture(mode=>{modes.Add(mode);return null;},()=>701);} catch(BackdropUnavailableException){slowRejected=true;}
Check(slowRejected&&modes.SequenceEqual(new uint[]{2}),"slow full-content failure cannot start another native call");
modes.Clear();var blackRejected=false;
try {BackdropPolicy.Capture(mode=>{modes.Add(mode);return new byte[64];},()=>20);} catch(BackdropUnavailableException){blackRejected=true;}
Check(blackRejected&&modes.SequenceEqual(new uint[]{2,0}),"black frames in both modes retain static fallback");
var pinRoundTrip=JsonSerializer.Deserialize<GlassSettings>(JsonSerializer.Serialize(settings with {KeepSettingsOnTop=false},GlassSettings.Json),GlassSettings.Json)!;
Check(!pinRoundTrip.KeepSettingsOnTop,"settings-window pin preference persists");
Check(!new GlassSettings().ExperimentalScreenCapture&&!JsonSerializer.Deserialize<GlassSettings>("{\"transparency\":65}",GlassSettings.Json)!.ExperimentalScreenCapture,"screen capture stays opt-in for new and legacy settings");
var screenSettings=JsonSerializer.Deserialize<GlassSettings>(JsonSerializer.Serialize(settings with {ExperimentalScreenCapture=true,UseWindowsGraphicsCapture=false,KeepSettingsOnTop=false,Transparency=67},GlassSettings.Json),GlassSettings.Json)!.Validated();
Check(screenSettings.ExperimentalScreenCapture&&!screenSettings.KeepSettingsOnTop&&screenSettings.Transparency==67,"screen capture switch persists without changing existing preferences");
Check(!(screenSettings with {ExperimentalScreenCapture=false}).Validated().ExperimentalScreenCapture,"turning screen capture off restores the window-capture selection");
Check(new GlassSettings().UseWindowsGraphicsCapture,"WGC trial selects window-only WGC by default");
var migratedWgc=JsonSerializer.Deserialize<GlassSettings>("{\"experimentalScreenCapture\":true,\"transparency\":67,\"keepSettingsOnTop\":false}",GlassSettings.Json)!.Validated();
Check(migratedWgc.UseWindowsGraphicsCapture&&!migratedWgc.ExperimentalScreenCapture&&migratedWgc.Transparency==67&&!migratedWgc.KeepSettingsOnTop,"WGC migration disables old screen feedback while retaining existing parameters");
var wgcRoundTrip=JsonSerializer.Deserialize<GlassSettings>(JsonSerializer.Serialize(screenSettings with {UseWindowsGraphicsCapture=true},GlassSettings.Json),GlassSettings.Json)!.Validated();
Check(wgcRoundTrip.UseWindowsGraphicsCapture&&!wgcRoundTrip.ExperimentalScreenCapture,"WGC selection persists and has priority over screen capture");
var seam=new BackdropComposite(2,1);seam.Add(new byte[]{0,0,255,255},1,1,0,0);
Check(!seam.Needs(0,0,1,1)&&seam.Needs(1,0,1,1),"covered foreground tiles do not require deeper window capture");
seam.Add(new byte[]{200,0,0,255},1,1,1,0);
Check(seam.Finish().SequenceEqual(new byte[]{0,0,255,255,200,0,0,255}),"adjacent windows compose at their exact screen positions");
var translucent=new BackdropComposite(1,1);translucent.Add(new byte[]{0,0,128,128},1,1,0,0);translucent.Add(new byte[]{200,0,0,255},1,1,0,0);
Check(translucent.Finish().SequenceEqual(new byte[]{100,0,128,255}),"premultiplied transparent overlays preserve the underlying window");
var emptyOverlay=new BackdropComposite(1,1);emptyOverlay.Add(new byte[4],1,1,0,0);emptyOverlay.Add(new byte[]{10,20,30,255},1,1,0,0);
Check(emptyOverlay.Finish().SequenceEqual(new byte[]{10,20,30,255}),"empty layered helper windows do not block the backdrop");
var missingBackdrop=false;try{new BackdropComposite(1,1).Finish();}catch(BackdropUnavailableException){missingBackdrop=true;}
Check(missingBackdrop,"uncovered background pixels retain static fallback instead of black fill");
emptyOverlay.Add(new byte[]{255,255,255,255},1,1,0,0);
Check(emptyOverlay.Finish().SequenceEqual(new byte[]{10,20,30,255}),"opaque foreground is not overwritten by deeper windows");
var shifted=new BackdropComposite(1,1);shifted.Add(new byte[]{255,0,0,255,0,255,0,255},2,1,-1,0);
Check(shifted.Finish().SequenceEqual(new byte[]{0,255,0,255}),"negative screen placement clips source coordinates without shifting content");
var invalidAlpha=false;try{new BackdropComposite(1,1).Add(new byte[]{255,0,0,0},1,1,0,0);}catch(BackdropUnavailableException){invalidAlpha=true;}
Check(invalidAlpha,"invalid transparent buffers are rejected rather than painted through");
var extended=WindowsCapture.Expand(new byte[]{10,20,30,255,40,50,60,255},2,1,4,3,1,1);
var expectedEdgeRow=new byte[]{10,20,30,255,10,20,30,255,40,50,60,255,40,50,60,255};
Check(extended.SequenceEqual(expectedEdgeRow.Concat(expectedEdgeRow).Concat(expectedEdgeRow)),"off-screen padding extends the nearest edge without translating on-screen pixels");
var blocked=new BackdropComposite(2,1);blocked.Block(0,0,1,1);blocked.Add(new byte[]{10,20,30,255,40,50,60,255},2,1,0,0);
var partialFrame=blocked.FinishWithFallback(out var fallbackPixels);
Check(fallbackPixels==1&&partialFrame.SequenceEqual(new byte[]{0,0,0,0,40,50,60,255}),"unknown foreground pixels remain static rather than sampling a deeper window");
var alphaOptics=optical with {Blur=1};var alphaPad=OpticalRenderer.Padding(alphaOptics,1);var alphaWidth=lens.Width+2*alphaPad;var alphaHeight=lens.Height+2*alphaPad;
var blankRender=OpticalRenderer.Render(new byte[alphaWidth*alphaHeight*4],alphaWidth,alphaHeight,lens,alphaPad,alphaOptics);
Check(blankRender.All(v=>v==0),"unavailable backdrop cannot create a black optical layer or tint feedback");
var halfBackdrop=new byte[alphaWidth*alphaHeight*4];for(var y=0;y<alphaHeight;y++)for(var x=alphaWidth/2;x<alphaWidth;x++){var i=(y*alphaWidth+x)*4;halfBackdrop[i]=180;halfBackdrop[i+1]=90;halfBackdrop[i+2]=40;halfBackdrop[i+3]=255;}
var halfRender=OpticalRenderer.Render(halfBackdrop,alphaWidth,alphaHeight,lens,alphaPad,alphaOptics);
Check(halfRender[(40*240+20)*4+3]==0&&halfRender[(40*240+200)*4+3]==255&&Enumerable.Range(0,halfRender.Length/4).All(i=>halfRender[i*4]<=halfRender[i*4+3]&&halfRender[i*4+1]<=halfRender[i*4+3]&&halfRender[i*4+2]<=halfRender[i*4+3]),"blurred partial fallback stays premultiplied without black seams");
if(args.Contains("--screen-smoke")&&OperatingSystem.IsWindows()) {
    var screenPixels=WindowsCapture.CaptureScreen(0,0,32,16);
    Check(screenPixels.Length==32*16*4,"opt-in native screen capture returns the requested BGRA frame without saving an image");
}
var colorSettings=(settings with {ForegroundColor="#123abc",BackgroundColor="#224466",Contrast=1.4}).Validated();
Check(colorSettings.ForegroundColor=="#123ABC"&&colorSettings.BackgroundColor=="#224466"&&colorSettings.Contrast==1.4,"custom colors and contrast normalize without losing settings");
Check((settings with {ForegroundColor="<bad>",BackgroundColor="#GGGGGG",Contrast=double.NaN}).Validated().ForegroundColor==""&&(settings with {Contrast=double.NaN}).Validated().Contrast==1,"invalid colors and contrast use safe defaults");
var customValues=GlassResources.Parse(colorSettings with {Contrast=1});
Check(((SolidColorBrush)customValues["LG.Foreground"]!).Color.R==0x12,"font color updates the live foreground resource");
Check(((LinearGradientBrush)customValues["LG.Background"]!).GradientStops[1].Color.B==0x66,"background color updates the static material resource");
var coloredOptics=OpticalRenderer.Render(pattern,sw,sh,lens,pad,optical with {BackgroundColor="#FF0000",Transparency=0,Highlight=0});
Check(coloredOptics[center+2]>coloredOptics[center],"optical material uses the custom background tint");
var contrastOptics=OpticalRenderer.Render(pattern,sw,sh,lens,pad,optical with {Contrast=2});
Check(!contrastOptics.SequenceEqual(warped),"background contrast changes actual rendered pixels");
var glossBase=optical with {Gloss=0};
var noGloss=OpticalRenderer.Render(pattern,sw,sh,lens,pad,glossBase);
var gloss=OpticalRenderer.Render(pattern,sw,sh,lens,pad,glossBase with {Gloss=1});
Check(gloss.AsSpan(center,4).SequenceEqual(noGloss.AsSpan(center,4)),"liquid gloss leaves the central text area unchanged");
var rimPixel=(40*240+1)*4;
Check(gloss[rimPixel]+gloss[rimPixel+1]+gloss[rimPixel+2]>noGloss[rimPixel]+noGloss[rimPixel+1]+noGloss[rimPixel+2],"liquid gloss adds a visible rounded-edge reflection");
var oppositeGloss=OpticalRenderer.Render(pattern,sw,sh,lens,pad,glossBase with {Gloss=1},.9,.9);
Check(!gloss.SequenceEqual(oppositeGloss),"liquid reflection responds to light direction");
Check(Enumerable.Range(0,gloss.Length/4).All(i=>gloss[i*4]<=gloss[i*4+3]&&gloss[i*4+1]<=gloss[i*4+3]&&gloss[i*4+2]<=gloss[i*4+3]&&gloss[i*4+3]==noGloss[i*4+3]),"gloss preserves rounded coverage and premultiplied alpha");
Check((settings with {Gloss=double.NaN}).Validated().Gloss==.65&&(settings with {Gloss=99}).Validated().Gloss==1.5,"gloss validates nonfinite and out-of-range settings");
Check(JsonSerializer.Deserialize<GlassSettings>("{}",GlassSettings.Json)!.Gloss==.65&&JsonSerializer.Deserialize<GlassSettings>(JsonSerializer.Serialize(settings with {Gloss=0},GlassSettings.Json),GlassSettings.Json)!.Gloss==0,"legacy settings get gloss while an explicit off setting persists");
var staticGloss=(LinearGradientBrush)GlassResources.Parse(settings with {Gloss=1})["LG.Edge"]!;
var staticPlain=(LinearGradientBrush)GlassResources.Parse(settings with {Gloss=0})["LG.Edge"]!;
Check(staticGloss.GradientStops[0].Color.A>staticPlain.GradientStops[0].Color.A,"static fallback also receives a specular edge");
var continuity=new FrameContinuity();
Check(!continuity.CanHold(0,1000),"resize cannot hold a frame before the first successful presentation");
continuity.Presented(1000);
Check(continuity.CanHold(1100,1000)&&continuity.CanHold(1700,1000),"resize keeps the last good frame across repeated asynchronous size mismatches");
Check(!continuity.CanHold(1751,1000)&&!continuity.CanHold(999,1000),"resize continuity expires and never extends itself on discarded frames");
continuity.Presented(1800);
Check(continuity.CanHold(2400,1000),"a successful replacement renews the bounded continuity window");
var uniform=new byte[sw*sh*4];for(var i=0;i<uniform.Length;i+=4){uniform[i]=uniform[i+1]=uniform[i+2]=80;uniform[i+3]=255;}
var ribbonBase=OpticalRenderer.Render(uniform,sw,sh,lens,pad,glossBase);
var ribbon=OpticalRenderer.Render(uniform,sw,sh,lens,pad,glossBase with {Gloss=1});
Check(new[]{48,96,144,192}.All(x=>ribbon[(1*240+x)*4]-ribbonBase[(1*240+x)*4]>10),"long specular ribbon spans the straight edge instead of isolated bright spots");
Check(lens.Depth[40*240+1]>0&&lens.Depth[40*240+120]>lens.Depth[40*240+1]&&Math.Abs(lens.OffsetX[40*240+9])<.01,"lens shoulder joins the unwarped center smoothly");
var narrowLens=new LensMap(240,12,1,20,24);
Check(narrowLens.Weight[6*240+120]==0&&narrowLens.OffsetY[6*240+120]==0,"thin components retain a flat center when the requested lens band is too wide");
var portable=(GlassSettings.ApplePreset(true) with {OpticalFps=60,ForegroundColor="#335577",BackgroundColor="#123456",Contrast=1.3,Gloss=1.2,UseWindowsGraphicsCapture=false,ExperimentalScreenCapture=true,ExcludeFromCapture=false,KeepSettingsOnTop=false}).Validated();
var exported=GlassPreset.Export(portable);
Check(GlassPreset.Import(exported,new GlassSettings())==portable,"preset export and import round trip all appearance and capture parameters");
Check(GlassPreset.Import(JsonSerializer.Serialize(portable,GlassSettings.Json),settings)==portable,"old plain settings.json is a supported preset");
var partialPreset=GlassPreset.Import("{\"transparency\":75,\"gloss\":0}",portable);
Check(partialPreset==portable with {Transparency=75,Gloss=0},"partial presets preserve unspecified colors, capture and window preferences");
Check(GlassPreset.Import("{/*comment*/\"GLOSS\":1.1,}",portable).Gloss==1.1,"preset accepts readable JSON comments, trailing commas and legacy property casing");
foreach(var badPreset in new[]{"null","[]","{}","{\"unrelated\":123}","{\"gloss\":null}","{\"gloss\":\"bright\"}","{\"gloss\":1,\"GLOSS\":0}","{\"format\":\"other\",\"version\":1,\"settings\":{\"gloss\":1}}","{\"format\":\"classisland.liquidglass.preset\",\"version\":2,\"settings\":{\"gloss\":1}}"}) {
    var rejected=false;try{GlassPreset.Import(badPreset,portable);}catch(Exception e)when(e is InvalidDataException or JsonException){rejected=true;}
    Check(rejected,"invalid, unrelated or unsupported preset rejected before applying settings");
}
using(var stream=new MemoryStream(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(exported)).ToArray()))
    Check(await GlassPreset.ReadAsync(stream,settings)==portable,"preset file stream handles a UTF-8 BOM and all settings");
using(var stream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(new string(' ',GlassPreset.MaxLength+1)))) {
    var rejected=false;try{await GlassPreset.ReadAsync(stream,portable);}catch(InvalidDataException){rejected=true;}
    Check(rejected,"oversized preset stream is rejected without applying or reading an unbounded file");
}
// Representative strip benchmark includes blur and RGB bilinear sampling.
var benchmarkSettings=GlassSettings.ApplePreset(false);var benchmarkLens=new LensMap(1000,80,1,20,10);var bp=OpticalRenderer.Padding(benchmarkSettings,1);var bw=1000+2*bp;var bh=80+2*bp;var scene=OpticalPreview.CreateScene(bw,bh);
OpticalRenderer.Render(scene,bw,bh,benchmarkLens,bp,benchmarkSettings);
var watch=Stopwatch.StartNew();for(var n=0;n<5;n++)OpticalRenderer.Render(scene,bw,bh,benchmarkLens,bp,benchmarkSettings);watch.Stop();
Console.WriteLine($"CPU renderer benchmark: {watch.Elapsed.TotalMilliseconds/5:0.0} ms / 1000×80 strip on this machine (not Windows capture timing)");
if(args.Contains("--demo")) {
    const int dw=960,dh=360;var demo=OpticalPreview.CreateScene(dw,dh);var p=GlassSettings.ApplePreset(false);if(args.Contains("--no-gloss"))p=p with {Gloss=0};var lm=new LensMap(760,104,2,20,p.LensWidth);var padding=OpticalRenderer.Padding(p,2);var inputWidth=lm.Width+2*padding;var inputHeight=lm.Height+2*padding;var src=new byte[inputWidth*inputHeight*4];const int gx=100,gy=128;
    for(var y=0;y<inputHeight;y++)for(var x=0;x<inputWidth;x++)Array.Copy(demo,(Math.Clamp(y+gy-padding,0,dh-1)*dw+Math.Clamp(x+gx-padding,0,dw-1))*4,src,(y*inputWidth+x)*4,4);
    var glass=OpticalRenderer.Render(src,inputWidth,inputHeight,lm,padding,p);
    for(var y=0;y<lm.Height;y++)for(var x=0;x<lm.Width;x++){var si=(y*lm.Width+x)*4;var di=((y+gy)*dw+x+gx)*4;var a=glass[si+3]/255.0;for(var c=0;c<3;c++)demo[di+c]=(byte)Math.Clamp(glass[si+c]+demo[di+c]*(1-a),0,255);}
    Directory.CreateDirectory(".debug");using var stream=File.Create(".debug/optical-preview.ppm");var header=System.Text.Encoding.ASCII.GetBytes($"P6\n{dw} {dh}\n255\n");stream.Write(header);for(var i=0;i<dw*dh;i++)stream.Write(new[]{demo[i*4+2],demo[i*4+1],demo[i*4]});
    Console.WriteLine("Wrote deterministic optical preview (not a desktop screenshot).");
}
Console.WriteLine($"{checks} total plugin and optical checks passed");
