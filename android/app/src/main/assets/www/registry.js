// The widget registry: W[type] = { needs: [data kinds], bare?, create(box, ctx) -> { update(kind), destroy() } }.
// On its own so the widget modules can fill it while main.js is still loading.
export const W = {};

// A plugin's widget type (#40): plugin:<plugin id>:<widget id>. Every one of them is drawn by the same widget, W['plugin:*'],
// whether or not the plugin is installed and on: it says so in place of the widget when it is not.
const PLUGIN_TYPE = /^plugin:[a-z0-9][a-z0-9-]{1,39}:[a-z0-9][a-z0-9-]{0,23}$/;
/** A well-formed plugin widget type (the same test the agent applies). */
export const isPluginType = (type) => typeof type === 'string' && PLUGIN_TYPE.test(type);
export const widgetDef = (type) => W[type] || (isPluginType(type) ? W['plugin:*'] || null : null);
/** A widget type as a CSS class suffix: a plugin type has colons in it. */
export const typeClass = (type) => String(type).replace(/[^\w-]/g, '-');
