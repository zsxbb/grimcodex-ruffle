using System;
using System.Collections.Generic;
using System.Threading;
using Grimoire.Game;
using Newtonsoft.Json.Linq;

namespace Grimoire.Tools.AutoAttackRules
{
    public sealed class LiveRuntimeSnapshotProvider : IRuntimeCastAdapter
    {
        private readonly RuntimeOptions _options;

        public LiveRuntimeSnapshotProvider(RuntimeOptions options)
        {
            _options = options ?? new RuntimeOptions();
        }

        public RuntimeSnapshot Capture(long nowMs)
        {
            var snap = new RuntimeSnapshot
            {
                TimestampMs = nowMs,
                SelfKnown = false,
                TargetKnown = false,
                SelfAurasAvailable = false,
                TargetAurasAvailable = false
            };

            // 1. Self stats
            try
            {
                var selfLeaf = ReadJObject("world.myAvatar.dataLeaf");
                if (selfLeaf != null)
                {
                    snap.SelfKnown = true;
                    snap.SelfHp = ReadDouble(selfLeaf, "intHP");
                    snap.SelfHpMax = ReadDouble(selfLeaf, "intHPMax");
                    snap.SelfMp = ReadDouble(selfLeaf, "intMP");
                    snap.SelfMpMax = ReadDouble(selfLeaf, "intMPMax");
                    double? st = ReadDouble(selfLeaf, "intState");
                    if (st.HasValue)
                    {
                        snap.SelfAlive = st.Value > 0 && (snap.SelfHp ?? 1) > 0;
                        snap.SelfInCombat = ((int)st.Value) == 2;
                    }
                    else if (snap.SelfHp.HasValue)
                    {
                        snap.SelfAlive = snap.SelfHp.Value > 0;
                    }

                    // Parse live self auras (dataLeaf.auras has actual ts & dur).
                    if (selfLeaf["auras"] is JArray selfArr)
                    {
                        snap.SelfAurasAvailable = true;
                        PopulateAurasFromDataLeaf(selfArr, snap.SelfAuras);
                    }
                }
            }
            catch { }

            // Merge hudAuras fallback (stacks/dur) if present without claiming missing data as active.
            try
            {
                string user = Player.Username;
                if (!string.IsNullOrWhiteSpace(user))
                {
                    var hudSelf = ReadJObject($"world.uoTree['{user.ToLowerInvariant()}'].hudAuras");
                    if (hudSelf != null)
                    {
                        snap.SelfAurasAvailable = true;
                        MergeHudAuras(hudSelf, snap.SelfAuras);
                    }
                }
            }
            catch { }

            // 2. Target stats & auras
            try
            {
                bool hasTarget = Player.HasTarget;
                snap.TargetAvailable = hasTarget;
                snap.TargetKnown = true;

                if (hasTarget)
                {
                    var tgtLeaf = ReadJObject("world.myAvatar.target.dataLeaf");
                    var tgtObj = ReadJObject("world.myAvatar.target.objData");
                    if (tgtLeaf != null)
                    {
                        snap.TargetHp = ReadDouble(tgtLeaf, "intHP");
                        snap.TargetHpMax = ReadDouble(tgtLeaf, "intHPMax");
                        snap.TargetAlive = (snap.TargetHp ?? 0) > 0;
                        if (tgtLeaf["auras"] is JArray tArr)
                        {
                            snap.TargetAurasAvailable = true;
                            PopulateAurasFromDataLeaf(tArr, snap.TargetAuras);
                        }
                    }
                    else
                    {
                        snap.TargetKnown = false;
                    }

                    if (tgtObj != null)
                    {
                        snap.TargetId = tgtObj["MonMapID"]?.ToString() ?? tgtObj["entID"]?.ToString() ?? string.Empty;
                        snap.TargetName = tgtObj["strMonName"]?.ToString() ?? tgtObj["strUsername"]?.ToString() ?? string.Empty;
                    }
                    if (string.IsNullOrEmpty(snap.TargetId) && tgtLeaf != null)
                    {
                        snap.TargetId = tgtLeaf["MonMapID"]?.ToString() ?? tgtLeaf["entID"]?.ToString() ?? string.Empty;
                    }

                    var hudTgt = ReadJObject("world.myAvatar.target.dataLeaf.hudAuras");
                    if (hudTgt != null)
                    {
                        snap.TargetAurasAvailable = true;
                        MergeHudAuras(hudTgt, snap.TargetAuras);
                    }
                }
                else
                {
                    snap.TargetAurasAvailable = true;
                }
            }
            catch { }

            // 3. Active skill slots 1..6 -> world.actions.active[0..5]
            try
            {
                string rawActions = Flash.GetGameObject("world.actions.active");
                if (!string.IsNullOrWhiteSpace(rawActions) && rawActions != "null")
                {
                    var arr = JArray.Parse(rawActions);
                    for (int idx = 0; idx <= 5; idx++)
                    {
                        int slotNum = idx + 1;
                        if (idx >= arr.Count || !(arr[idx] is JObject sk))
                        {
                            snap.Slots[slotNum] = new SlotSnapshot { Slot = slotNum, Exists = false, Known = true };
                            continue;
                        }

                        int cdRemaining = 0;
                        bool ready = true;
                        try
                        {
                            cdRemaining = Player.SkillAvailable(idx.ToString());
                            ready = cdRemaining <= 0;
                        }
                        catch
                        {
                            ready = false;
                        }

                        bool isOk = sk["isOK"] == null || sk["isOK"].Value<bool>();
                        bool locked = sk["skillLock"] != null && sk["skillLock"].Value<bool>();
                        double? manaCost = ReadDouble(sk, "mp");
                        string name = sk["nam"]?.ToString() ?? string.Empty;
                        string tgt = sk["tgt"]?.ToString() ?? string.Empty;

                        snap.Slots[slotNum] = new SlotSnapshot
                        {
                            Slot = slotNum,
                            Exists = true,
                            Usable = isOk && !locked,
                            Ready = ready,
                            Locked = locked,
                            CooldownMs = Math.Max(0, cdRemaining),
                            ManaCost = manaCost,
                            Name = name,
                            TargetType = tgt,
                            Known = true
                        };
                    }
                }
            }
            catch { }

            return snap;
        }

        public CastAttemptResult TryCast(int slot, RuntimeSnapshot snapshot)
        {
            if (slot < 1 || slot > 6)
                return CastAttemptResult.Fail($"slot {slot} di luar rentang 1..6");

            int activeIdx = slot - 1;
            string idxStr = activeIdx.ToString();

            var s = snapshot?.GetSlot(slot);
            if (s != null && s.TargetType != "s" && s.TargetType != "f" && !Player.HasTarget)
                return CastAttemptResult.Fail("tidak ada target aktif");

            long beforeTs = ReadSkillTimestamp(idxStr);
            long beforeGcdTs = ReadGcdTimestamp();

            try
            {
                string cls = Player.EquippedClass ?? string.Empty;
                if (cls.IndexOf("Chrono Shadow", StringComparison.OrdinalIgnoreCase) >= 0)
                    Player.ForceUseSkill(idxStr);
                else
                    Player.UseSkill(idxStr);
            }
            catch (Exception ex)
            {
                return CastAttemptResult.Fail($"error cast: {ex.Message}");
            }

            // Confirm cast via skill `ts` or `GCDTS` advancement (works reliably for live AQW Flash).
            int timeoutMs = Math.Max(150, _options.CastConfirmTimeoutMs);
            int waited = 0;
            while (waited < timeoutMs)
            {
                Thread.Sleep(50);
                waited += 50;
                long afterTs = ReadSkillTimestamp(idxStr);
                long afterGcdTs = ReadGcdTimestamp();
                if ((beforeTs >= 0 && afterTs > beforeTs) || (beforeGcdTs >= 0 && afterGcdTs > beforeGcdTs))
                    return CastAttemptResult.Ok();
            }

            return CastAttemptResult.Fail($"cast slot {slot} tidak terkonfirmasi dalam {timeoutMs} ms");
        }

        private static void PopulateAurasFromDataLeaf(JArray arr, Dictionary<string, AuraData> target)
        {
            long epochNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 1000;
            foreach (var tok in arr)
            {
                if (!(tok is JObject a)) continue;
                string nam = a["nam"]?.ToString();
                if (string.IsNullOrWhiteSpace(nam)) continue;

                double? val = ReadDouble(a, "val");
                double stacks = (val.HasValue && val.Value > 0) ? Math.Ceiling(val.Value) : (val.HasValue ? val.Value : 1);
                double? durSec = ReadDouble(a, "dur");
                double? tsMs = ReadDouble(a, "ts");

                double? remSec = null;
                double? remPct = null;
                if (durSec.HasValue && durSec.Value > 0 && tsMs.HasValue)
                {
                    double elapsedMs = Math.Max(0, epochNow - tsMs.Value);
                    double totalMs = durSec.Value * 1000.0;
                    double remMs = Math.Max(0, totalMs - elapsedMs);
                    remSec = remMs / 1000.0;
                    remPct = Math.Max(0, Math.Min(100, remMs / totalMs * 100.0));
                }

                target[nam] = new AuraData
                {
                    Name = nam,
                    Active = true,
                    Stacks = stacks,
                    DurationSec = durSec,
                    RemainingSec = remSec,
                    RemainingPct = remPct,
                    Known = true
                };
            }
        }

        private static void MergeHudAuras(JObject hud, Dictionary<string, AuraData> target)
        {
            foreach (var prop in hud.Properties())
            {
                if (!(prop.Value is JObject o)) continue;
                string nam = prop.Name;
                if (string.IsNullOrWhiteSpace(nam)) continue;

                double? n = ReadDouble(o, "n");
                double? dur = ReadDouble(o, "dur");
                if (target.TryGetValue(nam, out var existing))
                {
                    if (n.HasValue && !existing.Stacks.HasValue) existing.Stacks = n.Value;
                    if (dur.HasValue && (!existing.DurationSec.HasValue || existing.DurationSec.Value <= 0)) existing.DurationSec = dur.Value;
                }
                else
                {
                    target[nam] = new AuraData
                    {
                        Name = nam,
                        Active = true,
                        Stacks = n ?? 1,
                        DurationSec = dur,
                        RemainingSec = null,
                        RemainingPct = null,
                        Known = true
                    };
                }
            }
        }

        private static long ReadSkillTimestamp(string activeIdx)
        {
            try
            {
                string raw = Flash.GetGameObject($"world.actions.active[{activeIdx}].ts");
                if (double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d))
                    return (long)d;
            }
            catch { }
            return -1;
        }

        private static long ReadGcdTimestamp()
        {
            try
            {
                string raw = Flash.GetGameObject("world.GCDTS");
                if (double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d))
                    return (long)d;
            }
            catch { }
            return -1;
        }

        private static JObject ReadJObject(string path)
        {
            try
            {
                string raw = Flash.GetGameObject(path);
                if (string.IsNullOrWhiteSpace(raw) || raw == "null" || raw == "undefined")
                    return null;
                return JObject.Parse(raw);
            }
            catch
            {
                return null;
            }
        }

        private static double? ReadDouble(JObject obj, string key)
        {
            if (obj == null) return null;
            var tok = obj[key];
            if (tok == null || tok.Type == JTokenType.Null || tok.Type == JTokenType.Undefined) return null;
            if (tok.Type == JTokenType.Integer || tok.Type == JTokenType.Float) return tok.Value<double>();
            if (double.TryParse(tok.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d))
                return d;
            return null;
        }
    }
}
