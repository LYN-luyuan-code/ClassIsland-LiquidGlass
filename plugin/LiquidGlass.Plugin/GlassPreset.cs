using System.Text;
using System.Text.Json;

namespace LiquidGlass.Plugin;

/// <summary>Portable settings only; never contains theme rollback state or paths.</summary>
public static class GlassPreset
{
    public const string Format = "classisland.liquidglass.preset";
    public const int MaxLength = 65536;

    public static string Export(GlassSettings settings) => JsonSerializer.Serialize(new {
        format=Format, version=1, settings=settings.Validated()
    },GlassSettings.Json);

    public static GlassSettings Import(string json,GlassSettings current)
    {
        if(json.Length>MaxLength)throw new InvalidDataException("预设文件过大（最多 64K 字符）。");
        using var document=JsonDocument.Parse(json.TrimStart('\uFEFF'),new JsonDocumentOptions {MaxDepth=16,AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
        var root=Object(document.RootElement);
        var settings=root;
        if(root.TryGetValue("format",out var format)) {
            if(format.ValueKind!=JsonValueKind.String||format.GetString()!=Format)
                throw new InvalidDataException("这不是 Liquid Glass 预设文件。");
            if(!root.TryGetValue("version",out var version)||version.ValueKind!=JsonValueKind.Number||!version.TryGetInt32(out var number)||number!=1)
                throw new InvalidDataException("不支持此预设版本，请更新插件。");
            if(!root.TryGetValue("settings",out var values))throw new InvalidDataException("预设缺少参数。");
            settings=Object(values);
        }
        var merged=Object(JsonSerializer.SerializeToElement(current.Validated(),GlassSettings.Json));
        var count=0;
        foreach(var (key,value) in settings)if(merged.ContainsKey(key)) {
            if(value.ValueKind==JsonValueKind.Null)throw new InvalidDataException("参数不能为空："+key);
            merged[key]=value;count++;
        }
        if(count==0)throw new InvalidDataException("文件没有可识别的玻璃参数。");
        return (JsonSerializer.Deserialize<GlassSettings>(JsonSerializer.Serialize(merged),GlassSettings.Json)
            ??throw new InvalidDataException("预设参数无效。")).Validated();
    }
    private static Dictionary<string,JsonElement> Object(JsonElement value)
    {
        if(value.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("预设和参数必须是 JSON 对象。");
        var result=new Dictionary<string,JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach(var property in value.EnumerateObject())
            if(!result.TryAdd(property.Name,property.Value))throw new InvalidDataException("预设包含重复字段："+property.Name);
        return result;
    }
    public static async Task<GlassSettings> ReadAsync(Stream stream,GlassSettings current)
    {
        using var reader=new StreamReader(stream,new UTF8Encoding(false,true),true,4096,leaveOpen:true);
        var text=new StringBuilder();var buffer=new char[4096];int read;
        while((read=await reader.ReadAsync(buffer.AsMemory()))>0) {
            if(text.Length+read>MaxLength)throw new InvalidDataException("预设文件过大（最多 64K 字符）。");
            text.Append(buffer,0,read);
        }
        return Import(text.ToString(),current);
    }
}
