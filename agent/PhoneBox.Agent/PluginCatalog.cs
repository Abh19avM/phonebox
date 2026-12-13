using System.Text.Json;
using System.Text.Json.Nodes;

namespace PhoneBox.Agent;

/// <summary>
/// The widget catalog the settings page loads (<c>GET /api/catalog</c>): the built-in widgets, then the widgets of every
/// plugin that is switched on (#40), filed under a <b>Plugins</b> category. Only an enabled plugin whose files still match
/// what the user approved is offered, so a plugin that is off, changed or removed adds nothing to place. A plugin's widget
/// carries its own options in the same schema as <c>widgets.json</c>, and the plugin it came from, for the plugin mark in
/// the layout editor. Names, descriptions and option labels are the plugin's own text: the page shows them as text only.
/// </summary>
public static class PluginCatalog
{
    public const string Category = "Plugins";
    /// <summary>The catalog icon of every plugin widget: a plain emoji, so nothing from the plugin is ever markup.</summary>
    public const string Icon = "🧩";

    public static IEnumerable<JsonObject> Widgets(PluginStore store, AgentConfig config)
    {
        foreach (var entry in store.Entries)
        {
            if (entry.Plugin is not { } plugin || entry.Problem is not null || store.StatusOf(entry, config.Plugins) != PluginStatus.On) continue;
            var m = plugin.Manifest;
            foreach (var w in m.Widgets)
                yield return new JsonObject
                {
                    ["type"] = PluginIds.WidgetType(m.Id, w.Id),
                    ["category"] = Category,
                    ["name"] = w.Name,
                    ["icon"] = Icon,
                    ["desc"] = w.Desc,
                    ["w"] = w.W, ["h"] = w.H, ["minW"] = w.MinW, ["minH"] = w.MinH,
                    ["options"] = new JsonArray(w.Options.Select(o => (JsonNode?)JsonNode.Parse(o.Raw.GetRawText())).ToArray()),
                    ["plugin"] = new JsonObject { ["id"] = m.Id, ["name"] = m.Name },
                };
        }
    }

    /// <summary>The whole <c>/api/catalog</c> answer.</summary>
    public static string Json(PluginStore store, AgentConfig config)
    {
        var widgets = JsonNode.Parse(Catalog.WidgetsJson)!.AsArray();
        foreach (var w in Widgets(store, config)) widgets.Add(w);
        return $"{{\"cols\":{Catalog.Cols},\"rows\":{Catalog.Rows},\"maxRows\":{Catalog.MaxRows},\"widgets\":{widgets.ToJsonString()},\"templates\":{Catalog.TemplatesJson}}}";
    }
}
