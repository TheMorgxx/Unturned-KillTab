using System;
using System.Collections.Generic;
using System.Collections;
using Rocket.Core.Plugins;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Events;
using Rocket.Unturned.Player;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using Rocket.API;
using Rocket.Core;
using Rocket.Unturned;

namespace KillTab
{
    public class KillTabPlugin : RocketPlugin<KillTabConfiguration>
    {
        public static KillTabPlugin Instance { get; private set; }
        private readonly Queue<string> _killHistory = new Queue<string>();
        private readonly List<string> _assistsCache = new List<string>();

        // ─── Цвета сообщений в чате (UnityEngine.Color для UnturnedChat.Say) ───
        private static readonly Color ColorDefault = Color.white;
        private static readonly Color ColorVip     = new Color(1f, 0.84f, 0f);    // #FFD700 жёлтый
        private static readonly Color ColorElite   = new Color(0f, 1f,    1f);    // #00FFFF бирюзовый

        protected override void Load()
        {
            Instance = this;
            UnturnedPlayerEvents.OnPlayerDeath += OnPlayerDeath;
            U.Events.OnPlayerConnected += OnPlayerConnected;
            Rocket.Core.Logging.Logger.Log("[KillTab] Плагин загружен.");
        }

        protected override void Unload()
        {
            UnturnedPlayerEvents.OnPlayerDeath -= OnPlayerDeath;
            U.Events.OnPlayerConnected -= OnPlayerConnected;
            _killHistory.Clear();
            StopAllCoroutines();
            Instance = null;
        }

        private void OnPlayerConnected(UnturnedPlayer player)
        {
            StartCoroutine(ApplyVipColorDelayed(player));
        }

        private IEnumerator ApplyVipColorDelayed(UnturnedPlayer player)
        {
            yield return new WaitForSeconds(1f);
            if (player == null || player.Player == null) yield break;

            if (HasGroup(player, "vip"))
                ApplyColoredName(player, "#FFD700");
            else if (HasGroup(player, "marshal") || HasGroup(player, "general"))
                ApplyColoredName(player, "#00FFFF");
        }

        private void ApplyColoredName(UnturnedPlayer player, string hexColor)
        {
            try
            {
                string safeName    = SanitizeName(player.DisplayName);
                string coloredName = $"<color={hexColor}>{safeName}</color>";

                if (Configuration.Instance.VipNametagEffectId > 0)
                {
                    // СТАЛО:
                    foreach (var client in Provider.clients)
                    {
#pragma warning disable CS0618
                        EffectManager.sendUIEffect(
                            Configuration.Instance.VipNametagEffectId,
                            Configuration.Instance.VipNametagKey,
                            client.transportConnection,
                            true);
                        EffectManager.sendUIEffectText(
                            Configuration.Instance.VipNametagKey,
                            client.transportConnection,
                            true,
                            "VipName_" + player.CSteamID.m_SteamID,
                            coloredName);
#pragma warning restore CS0618
                    }
                }
            }
            catch (Exception ex)
            {
                Rocket.Core.Logging.Logger.LogError("[KillTab] ApplyColoredName error: " + ex.Message);
            }
        }

        private bool HasGroup(UnturnedPlayer player, string groupName)
        {
            if (player == null || player.Player == null) return false;
            try
            {
                var groups = R.Permissions.GetGroups(player, false);
                if (groups == null) return false;
                foreach (var group in groups)
                {
                    if (string.Equals(group.Id, groupName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch (Exception ex)
            {
                Rocket.Core.Logging.Logger.LogError($"[KillTab] HasGroup({groupName}) error: {ex.Message}");
            }
            return false;
        }

        private enum PlayerRank { Default, Vip, Elite }

        private PlayerRank GetPlayerRank(UnturnedPlayer player)
        {
            if (player == null || player.Player == null) return PlayerRank.Default;
            if (HasGroup(player, "marshal") || HasGroup(player, "general")) return PlayerRank.Elite;
            if (HasGroup(player, "vip")) return PlayerRank.Vip;
            return PlayerRank.Default;
        }

        private Color GetChatColor(UnturnedPlayer player)
        {
            switch (GetPlayerRank(player))
            {
                case PlayerRank.Elite: return ColorElite;
                case PlayerRank.Vip:   return ColorVip;
                default:               return ColorDefault;
            }
        }

        private static string GetFraction(ulong steamId)
        {
            try
            {
                Type fractionType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    fractionType = asm.GetType("FractionSelect.Class1");
                    if (fractionType != null) break;
                }
                if (fractionType == null) return string.Empty;

                var instanceProp = fractionType.GetProperty("Instance",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (instanceProp == null) return string.Empty;

                object instance = instanceProp.GetValue(null, null);
                if (instance == null) return string.Empty;

                object dbObj = null;

                var dbProp = fractionType.GetProperty("Database",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (dbProp != null)
                    dbObj = dbProp.GetValue(instance, null);

                if (dbObj == null)
                {
                    var dbField = fractionType.GetField("Database",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                    if (dbField != null)
                        dbObj = dbField.GetValue(instance);
                }

                if (dbObj == null) return string.Empty;

                var dictType   = dbObj.GetType();
                var tryGetValue = dictType.GetMethod("TryGetValue");
                if (tryGetValue == null) return string.Empty;

                object[] args = new object[] { steamId, null };
                bool found = (bool)tryGetValue.Invoke(dbObj, args);
                if (!found || args[1] == null) return string.Empty;

                object playerData = args[1];
                Type pdType = playerData.GetType();

                var fracProp = pdType.GetProperty("Fraction",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (fracProp != null)
                    return fracProp.GetValue(playerData, null) as string ?? string.Empty;

                var fracField = pdType.GetField("Fraction",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (fracField != null)
                    return fracField.GetValue(playerData) as string ?? string.Empty;
            }
            catch (Exception ex)
            {
                Rocket.Core.Logging.Logger.LogError("[KillTab] GetFraction reflection error: " + ex.Message);
            }
            return string.Empty;
        }

        // ─── ИНТЕГРАЦИЯ ТЕГА КЛАНА ИЗ FwsClanPlugin ───
        // Reflection, по аналогии с GetFraction — без прямой ссылки на сборку.
        private static string GetClanTag(ulong steamId)
        {
            try
            {
                Type clanPluginType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    clanPluginType = asm.GetType("Fws.FwsClanPlugin");
                    if (clanPluginType != null) break;
                }
                if (clanPluginType == null) return string.Empty;

                var instanceProp = clanPluginType.GetProperty("Instance",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (instanceProp == null) return string.Empty;

                object instance = instanceProp.GetValue(null, null);
                if (instance == null) return string.Empty;

                var method = clanPluginType.GetMethod("GetPlayerClanTag",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (method == null) return string.Empty;

                object result = method.Invoke(instance, new object[] { steamId });
                return result as string ?? string.Empty;
            }
            catch (Exception ex)
            {
                Rocket.Core.Logging.Logger.LogError("[KillTab] GetClanTag reflection error: " + ex.Message);
            }
            return string.Empty;
        }
        // ───────────────────────────────────────────────

        private string GetPlayerTagAndName(UnturnedPlayer player)
        {
            try
            {
                if (player == null || player.Player == null) return "";

                string safeName = SanitizeName(player.DisplayName);
                string nameColor = "#FFFFFF";

                if (HasGroup(player, "marshal") || HasGroup(player, "general")) 
                    nameColor = "#00FFFF";
                else if (HasGroup(player, "vip")) 
                    nameColor = "#FFD700";

                string coloredName = $"<color={nameColor}>{safeName}</color>";

                string fraction = GetFraction(player.CSteamID.m_SteamID);

                // ─── ТЕГ КЛАНА (FwsClanPlugin) ───
                string clanTag = GetClanTag(player.CSteamID.m_SteamID);
                string clanPart = string.IsNullOrEmpty(clanTag)
                    ? ""
                    : $"<color=#FFFFFF>[{SanitizeName(clanTag)}]</color> ";
                // ──────────────────────────────────

                if (string.IsNullOrEmpty(fraction)) return clanPart + coloredName;

                if (fraction.Equals("Usa", StringComparison.OrdinalIgnoreCase))
                {
                    if (HasGroup(player, "marshal"))
                        return $"<color=#FFFFFF>[USA]</color> {clanPart}<color=#00FFFF>Marshal</color> {coloredName}";
                    return $"<color=#FFFFFF>[USA]</color> {clanPart}{coloredName}";
                }

                if (fraction.Equals("rf", StringComparison.OrdinalIgnoreCase))
                {
                    if (HasGroup(player, "general"))
                        return $"<color=#FFFFFF>[RF]</color> {clanPart}<color=#00FFFF>General</color> {coloredName}";
                    return $"<color=#FFFFFF>[RF]</color> {clanPart}{coloredName}";
                }

                return $"<color=#FFFFFF>[{SanitizeName(fraction)}]</color> {clanPart}{coloredName}";
            }
            catch (Exception ex)
            {
                Rocket.Core.Logging.Logger.LogError("[KillTab] GetPlayerTagAndName error: " + ex.Message);
            }
            return "";
        }

        private void OnPlayerDeath(UnturnedPlayer victim, EDeathCause cause, ELimb limb, CSteamID killerId)
        {
            try
            {
                if (victim == null || victim.Player == null) return;

                string victimFullName = GetPlayerTagAndName(victim);
                string newMessage;

                string pvpTemplate = !string.IsNullOrEmpty(Configuration.Instance.PvPMessage)
                    ? Configuration.Instance.PvPMessage
                    : "<color=#FFFFFF>{Killer} убил {Victim} с {Distance}м.</color>";

                string pveTemplate = !string.IsNullOrEmpty(Configuration.Instance.PvEMessage)
                    ? Configuration.Instance.PvEMessage
                    : "<color=#FFFFFF>{Victim} {Reason}.</color>";

                if (killerId != CSteamID.Nil && killerId != victim.CSteamID)
                {
                    UnturnedPlayer killer = UnturnedPlayer.FromCSteamID(killerId);
                    if (killer != null && killer.Player != null)
                    {
                        string killerFullName = GetPlayerTagAndName(killer);

                        // ─── ИНТЕГРАЦИЯ АССИСТОВ ИЗ CapturePointsPlugin ───
                        try
                        {
                            // Optional: assists come from the capture-points plugin if it is installed
                            object killRewards = FactionBridge.GetMember(FactionBridge.CapturePointsPlugin, "KillRewards");
                            var getAssists = killRewards?.GetType().GetMethod("GetTopAssistants");
                            if (getAssists != null)
                            {
                                _assistsCache.Clear();
                                getAssists.Invoke(killRewards, new object[]
                                {
                                    victim.CSteamID.m_SteamID,
                                    killer.CSteamID.m_SteamID,
                                    _assistsCache
                                });

                                if (_assistsCache.Count > 0)
                                {
                                    string assistStr = string.Join(" + ", _assistsCache);
                                    killerFullName = killerFullName + " <color=#FFFFFF>+</color> " + assistStr;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Rocket.Core.Logging.Logger.LogError("[KillTab] Ошибка получения ассистов: " + ex.Message);
                        }
                        // ──────────────────────────────────────────────────

                        int meters = Mathf.RoundToInt(Vector3.Distance(killer.Position, victim.Position));

                        newMessage = pvpTemplate
                            .Replace("{Killer}",   killerFullName)
                            .Replace("{Victim}",   victimFullName)
                            .Replace("{Distance}", meters.ToString());
                    }
                    else
                    {
                        string reason = GetDeathReason(cause);
                        newMessage = pveTemplate
                            .Replace("{Victim}", victimFullName)
                            .Replace("{Reason}", reason);
                    }
                }
                else
                {
                    string reason = GetDeathReason(cause);
                    newMessage = pveTemplate
                        .Replace("{Victim}", victimFullName)
                        .Replace("{Reason}", reason);
                }

                if (string.IsNullOrEmpty(newMessage)) return;

                _killHistory.Enqueue(newMessage);
                while (_killHistory.Count > 15)
                    _killHistory.Dequeue();
                

                UpdateAllScreens();

                if (Configuration.Instance.SendToChat)
                {
                    Color chatColor = GetChatColor(victim);
                    UnturnedChat.Say(StripRichText(newMessage), chatColor);
                }

                StartCoroutine(MessageTimer());
            }
            catch (Exception ex)
            {
                Rocket.Core.Logging.Logger.LogException(ex, "KillTab UI Error");
            }
        }
        

        private void UpdateAllScreens()
        {
            string combined = string.Join("\n", _killHistory.ToArray());
            ushort uiId  = Configuration.Instance.UiEffectId;
            short  uiKey = Configuration.Instance.UiKey;

            // СТАЛО:
            foreach (var client in Provider.clients)
            {
#pragma warning disable CS0618
                EffectManager.sendUIEffect(uiId, uiKey, client.transportConnection, true);
                EffectManager.sendUIEffectText(uiKey, client.transportConnection, true, "KillText", combined);
#pragma warning restore CS0618
            }
        }

        private IEnumerator MessageTimer()
        {
            yield return new WaitForSeconds(5f);
            if (_killHistory.Count > 0)
            {
                _killHistory.Dequeue();
                UpdateAllScreens();
            }
        }

        private static string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            return name.Replace("<", "‹").Replace(">", "›");
        }

        private static string StripRichText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new System.Text.StringBuilder();
            bool inTag = false;
            foreach (char c in text)
            {
                if (c == '<') { inTag = true; continue; }
                if (c == '>') { inTag = false; continue; }
                if (!inTag) sb.Append(c);
            }
            return sb.ToString();
        }

        private string GetDeathReason(EDeathCause cause)
        {
            switch (cause)
            {
                case EDeathCause.SUICIDE:   return "совершил суицид";
                case EDeathCause.BONES:     return "разбился насмерть";
                case EDeathCause.BLEEDING:  return "истёк кровью";
                case EDeathCause.FOOD:      return "умер от голода";
                case EDeathCause.WATER:     return "умер от жажды";
                case EDeathCause.FREEZING:  return "замёрз насмерть";
                case EDeathCause.BURNING:   return "сгорел";
                case EDeathCause.INFECTION: return "умер от радиации";
                case EDeathCause.ZOMBIE:    return "был съеден зомби";
                case EDeathCause.ANIMAL:    return "был растерзан животным";
                case EDeathCause.BREATH:    return "задохнулся";
                case EDeathCause.ROADKILL:  return "был сбит машиной";
                case EDeathCause.VEHICLE:   return "взорвался в транспорте";
                case EDeathCause.SENTRY:    return "был убит турелью";
                case EDeathCause.SHRED:     return "был разорван на куски";
                case EDeathCause.CHARGE:    return "подорвался на взрывчатке";
                case EDeathCause.SPLASH:    return "убит взрывной волной";
                case EDeathCause.MISSILE:   return "был взорван ракетой";
                case EDeathCause.GRENADE:   return "подорвался на гранате";
                case EDeathCause.LANDMINE:  return "подорвался на мине";
                default:                    return "погиб";
            }
        }
    }

    public class KillTabConfiguration : IRocketPluginConfiguration
    {
        public ushort UiEffectId;
        public short  UiKey;
        public string PvPMessage;
        public string PvEMessage;
        public ushort VipNametagEffectId;
        public short  VipNametagKey;
        public bool   SendToChat;

        public void LoadDefaults()
        {
            UiEffectId         = 61337;
            UiKey              = 12345;
            PvPMessage         = "";
            PvEMessage         = "";
            VipNametagEffectId = 0;
            VipNametagKey      = 0;
            SendToChat         = false;
        }
    }
}