using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CyberCrickets.Battle
{
    // Shared pure parser so import validation can be tested without modifying assets.
    public static class UnitCsvReader
    {
        public const string Header = "unitId,name,layer,armorKind,hp,armor,damage,period,range,speed,radius,targets,critChance,critMultiplier,bonusLight,bonusHeavy,penetration,aoeRadius,estimatedHits,hps,functionScore,skill,delivery";
        private static readonly HashSet<string> SkillFields = new HashSet<string>(StringComparer.Ordinal)
        { "projectileSpeed", "windup", "fuse", "minRange", "flightTime", "maxJumps", "jumpFactor", "jumpRadius", "slowFactor", "slowDuration", "healPeriod", "auraRadius", "attackRateMultiplier", "armorReduction", "armorReductionDuration", "maxTargets", "secondFactor", "thirdFactor", "reflectDamage", "executeHpThreshold", "executeMultiplier" };

        public static List<UnitParameters> Read(string unitsCsv, string skillsCsv)
        {
            var rows = Parse(unitsCsv);
            if (rows.Count < 2 || string.Join(",", rows[0]) != Header) throw new FormatException("Unit CSV header does not match the required schema.");
            var units = new List<UnitParameters>();
            var byId = new Dictionary<string, UnitParameters>(StringComparer.Ordinal);
            for (var i = 1; i < rows.Count; i++)
            {
                var row = rows[i]; if (row.Count != 23) throw new FormatException("Unit CSV row " + (i + 1) + ": expected 23 fields.");
                foreach (var cell in row) if (string.IsNullOrWhiteSpace(cell)) throw new FormatException("Unit CSV row " + (i + 1) + ": blank field.");
                var id = row[0];
                if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^U[0-9]{2}$") || byId.ContainsKey(id))
                    throw new FormatException("Invalid or duplicate unit ID: " + id);
                var unit = new UnitParameters { unitId = id, displayName = row[1],
                    layer = ParseLayer(row[2]), armorKind = ParseArmor(row[3]), hp = Number(row[4]), armor = Number(row[5]),
                    damage = Number(row[6]), period = Number(row[7]), range = Number(row[8]), speed = Number(row[9]), radius = Number(row[10]),
                    targets = ParseTargets(row[11]), critChance = Number(row[12]), critMultiplier = Number(row[13]),
                    bonusLight = Number(row[14]), bonusHeavy = Number(row[15]), penetration = Number(row[16]),
                    aoeRadius = Number(row[17]), estimatedHits = Number(row[18]), hps = Number(row[19]), functionScore = Number(row[20]),
                    skill = NamedEnum<SkillId>(row[21]), delivery = NamedEnum<AttackDelivery>(row[22]) };
                unit.Validate(); units.Add(unit); byId.Add(id, unit);
            }
            var skills = Parse(skillsCsv);
            if (skills.Count < 1 || string.Join(",", skills[0]) != "unitId,field,value") throw new FormatException("Skill CSV header must be unitId,field,value.");
            var overrides = new Dictionary<string, Dictionary<string, float>>(StringComparer.Ordinal);
            for (var i = 1; i < skills.Count; i++)
            {
                var row = skills[i]; if (row.Count != 3) throw new FormatException("Skill row " + (i + 1) + ": expected 3 fields.");
                if (row[0] != "ALL" && !byId.ContainsKey(row[0])) throw new FormatException("Unknown skill unit ID: " + row[0]);
                var value = Number(row[2]); ValidateSkillEntry(row[0], row[1], value);
                if (!overrides.TryGetValue(row[0], out var fields)) overrides[row[0]] = fields = new Dictionary<string, float>(StringComparer.Ordinal);
                if (fields.ContainsKey(row[1])) throw new FormatException("Duplicate skill key: " + row[0] + "/" + row[1]);
                fields.Add(row[1], value);
            }
            foreach (var unit in units)
            {
                var fields = new SortedDictionary<string, float>(StringComparer.Ordinal);
                if (overrides.TryGetValue("ALL", out var defaults)) foreach (var pair in defaults) fields[pair.Key] = pair.Value;
                if (overrides.TryGetValue(unit.unitId, out var specific)) foreach (var pair in specific) fields[pair.Key] = pair.Value;
                if (!fields.ContainsKey("windup") || !fields.ContainsKey("projectileSpeed")) throw new FormatException("ALL windup and projectileSpeed are required.");
                var values = new List<SkillParameter>();
                foreach (var pair in fields) values.Add(new SkillParameter { field = pair.Key, value = pair.Value });
                unit.skillParameters = values.ToArray(); unit.Validate();
                if (unit.GetSkillValue("minRange", 0) > unit.range) throw new FormatException(unit.unitId + ": minimum range exceeds range.");
            }
            return units;
        }

        private static T NamedEnum<T>(string value) where T : struct
        {
            foreach (var name in Enum.GetNames(typeof(T))) if (name == value) return (T)Enum.Parse(typeof(T), value);
            throw new FormatException("Invalid " + typeof(T).Name + ": " + value);
        }
        private static MovementLayer ParseLayer(string value)
        { if (value == "地") return MovementLayer.Ground; if (value == "空") return MovementLayer.Air; throw new FormatException("Layer must be 地/空."); }
        private static ArmorKind ParseArmor(string value)
        { if (value == "轻") return ArmorKind.Light; if (value == "重") return ArmorKind.Heavy; throw new FormatException("Armor must be 轻/重."); }
        private static TargetMask ParseTargets(string value)
        { switch (value) { case "地": return TargetMask.Ground; case "空": return TargetMask.Air; case "双": return TargetMask.Both; case "无": return TargetMask.None; default: throw new FormatException("Targets must be 地/空/双/无."); } }
        private static float Number(string value)
        {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
                float.IsNaN(number) || float.IsInfinity(number) || number < 0) throw new FormatException("Invalid invariant number: " + value);
            return number;
        }
        public static void ValidateSkillEntry(string unitId, string field, float value)
        {
            if (!SkillFields.Contains(field) || (unitId == "ALL" && field != "windup" && field != "projectileSpeed"))
                throw new FormatException("Unknown or invalid global skill field: " + field);
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0) throw new FormatException("Invalid skill number.");
            if ((field == "maxJumps" || field == "maxTargets") && value != Math.Floor(value)) throw new FormatException(field + ": expected integer.");
            if ((field == "slowFactor" || field == "jumpFactor" || field == "secondFactor" || field == "thirdFactor" || field == "executeHpThreshold") && value > 1)
                throw new FormatException(field + ": expected 0..1.");
            if (field != "windup" && field != "minRange" && field != "armorReduction" && field != "reflectDamage" && field != "maxJumps" && value <= 0)
                throw new FormatException(field + ": expected positive value.");
        }

        public static List<List<string>> Parse(string text)
        {
            var rows = new List<List<string>>(); var row = new List<string>(); var cell = new StringBuilder(); var quoted = false;
            text = (text ?? "").TrimStart('\uFEFF');
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '"')
                {
                    if (quoted && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = !quoted;
                }
                else if (!quoted && c == ',') { row.Add(cell.ToString().Trim()); cell.Clear(); }
                else if (!quoted && (c == '\r' || c == '\n'))
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString().Trim()); cell.Clear();
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row);
                    row = new List<string>();
                }
                else cell.Append(c);
            }
            if (quoted) throw new FormatException("Unclosed CSV quote.");
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString().Trim()); rows.Add(row); }
            return rows;
        }
    }
}
