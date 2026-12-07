using System;
using System.Collections;
using System.Reflection;

namespace KillTab
{
    /// <summary>
    /// Optional integration with a faction plugin (FractionSelect) and a capture-points plugin,
    /// done through reflection so this plugin compiles and runs on its own.
    /// If those plugins are not installed, every method simply returns "no data".
    /// </summary>
    internal static class FactionBridge
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic |
                                         BindingFlags.Instance | BindingFlags.Static;

        private static Type FindType(string fullName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        private static object Member(object target, Type type, string name)
        {
            if (type == null) return null;
            PropertyInfo p = type.GetProperty(name, Any);
            if (p != null) return p.GetValue(p.GetGetMethod(true).IsStatic ? null : target, null);
            FieldInfo f = type.GetField(name, Any);
            if (f != null) return f.GetValue(f.IsStatic ? null : target);
            return null;
        }

        private static object Member(object target, string name) =>
            target == null ? null : Member(target, target.GetType(), name);

        /// <summary>Instance of the faction plugin, or null if it isn't loaded.</summary>
        public static object FactionPlugin
        {
            get
            {
                Type t = FindType("FractionSelect.Class1");
                return t == null ? null : Member(null, t, "Instance");
            }
        }

        /// <summary>Player's faction id (e.g. "USA" / "RF"), or null if unknown.</summary>
        public static string GetFaction(ulong steamId)
        {
            try
            {
                if (!(Member(FactionPlugin, "Database") is IDictionary db) || !db.Contains(steamId)) return null;
                return Member(db[steamId], "Fraction") as string;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Reads a value from the faction plugin's configuration.</summary>
        public static T GetFactionConfig<T>(string name, T fallback = default)
        {
            try
            {
                object cfg = Member(Member(FactionPlugin, "Configuration"), "Instance");
                object value = Member(cfg, name);
                return value is T typed ? typed : fallback;
            }
            catch
            {
                return fallback;
            }
        }

        /// <summary>Instance of the capture-points plugin, or null if it isn't loaded.</summary>
        public static object CapturePointsPlugin
        {
            get
            {
                Type t = FindType("PointsPlugin.CapturePointsPlugin");
                return t == null ? null : Member(null, t, "Instance");
            }
        }

        public static object GetMember(object target, string name) => Member(target, name);
    }
}
