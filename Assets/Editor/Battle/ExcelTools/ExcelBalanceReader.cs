using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using CyberCrickets.Battle;
using ExcelDataReader;

namespace CyberCrickets.ExcelTools
{
    public sealed class ExcelBalanceData
    {
        public List<UnitParameters> Units;
        public string UnitsCsv, SkillsCsv;
        public readonly List<string> Warnings = new List<string>();
    }

    // Editor-only. Imported input cells must be literal values; analytical formula columns are ignored.
    public static class ExcelBalanceReader
    {
        private sealed class Row { public int Number; public string[] Cells; }
        private sealed class Sheet
        {
            public string Name;
            public readonly List<Row> Rows = new List<Row>();
            public readonly HashSet<string> Formulas = new HashSet<string>();
            public readonly HashSet<string> Errors = new HashSet<string>();
        }
        private static readonly string[] ChineseHeaders =
        { "ID", "名称", "层", "甲类", "HP", "护甲", "基础伤害", "周期 秒", "边缘射程", "速度",
          "半径", "攻击资格", "暴击率", "暴击倍率", "轻甲加伤", "重甲加伤", "穿甲", "AOE半径",
          "估算命中数", "HPS", "功能分", "技能类型", "攻击方式" };
        private static readonly string[] Fields = UnitCsvReader.Header.Split(',');

        public static ExcelBalanceData Read(byte[] bytes, IDictionary<string, UnitParameters> existing)
        {
            var sheets = Load(bytes);
            if (!sheets.TryGetValue("兵种参数", out var units)) throw new FormatException("缺少工作表「兵种参数」。");
            if (!sheets.TryGetValue("技能参数", out var skills)) throw new FormatException("缺少工作表「技能参数」。");
            var result = new ExcelBalanceData();
            var unitHeader = Header(units, "ID", "unitId", "HP", "hp");
            var columns = Columns(units, unitHeader);
            var mapped = new int[23];
            for (var i = 0; i < mapped.Length; i++)
            {
                mapped[i] = Column(columns, ChineseHeaders[i], Fields[i]);
                if (i < 21 && mapped[i] < 0) throw new FormatException("兵种参数 第" + unitHeader.Number + "行：缺少列「" + ChineseHeaders[i] + "」。");
            }
            var rows = new List<string[]> { Fields };
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var locations = new Dictionary<string, int>();
            foreach (var row in units.Rows.Where(r => r.Number > unitHeader.Number))
            {
                if (mapped.Take(21).All(c => string.IsNullOrWhiteSpace(Cell(row, c)))) continue;
                var values = new string[23];
                for (var i = 0; i < 21; i++) values[i] = Input(units, row, mapped[i], ChineseHeaders[i]);
                var id = values[0];
                if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^U[0-9]{2}$")) throw Error(units, row, mapped[0], "ID必须为U加两位数字。");
                if (!seen.Add(id)) throw Error(units, row, mapped[0], "重复ID「" + id + "」。");
                locations[id] = row.Number;
                for (var i = 4; i <= 20; i++) if (i != 11) Number(units, row, mapped[i], values[i]);
                RequireEnum(units, row, mapped[2], values[2], "地", "空");
                RequireEnum(units, row, mapped[3], values[3], "轻", "重");
                RequireEnum(units, row, mapped[11], values[11], "地", "空", "双", "无");
                if (Float(values[4]) <= 0) throw Error(units, row, mapped[4], "HP必须大于0。");
                if (Float(values[7]) <= 0) throw Error(units, row, mapped[7], "攻击周期必须大于0。");
                if (Float(values[10]) < 0.18f || Float(values[10]) > 0.32f) throw Error(units, row, mapped[10], "半径必须在0.18–0.32之间。");
                if (Float(values[12]) > 1) throw Error(units, row, mapped[12], "暴击率必须在0–1之间。");
                if (Float(values[13]) < 1) throw Error(units, row, mapped[13], "暴击倍率至少为1。");
                if (Float(values[18]) < 1) throw Error(units, row, mapped[18], "估算命中数至少为1。");
                existing.TryGetValue(id, out var baseline);
                for (var i = 21; i < 23; i++)
                {
                    if (mapped[i] >= 0) values[i] = Input(units, row, mapped[i], ChineseHeaders[i]);
                    else
                    {
                        if (baseline == null) throw new FormatException("兵种参数 第" + row.Number + "行，新兵种" + id + "必须填写「技能类型/skill」和「攻击方式/delivery」列。");
                        values[i] = i == 21 ? baseline.skill.ToString() : baseline.delivery.ToString();
                    }
                }
                if (!Enum.TryParse(values[21], out SkillId skill) || !Enum.IsDefined(typeof(SkillId), skill))
                    throw Error(units, row, mapped[21], "无效技能类型「" + values[21] + "」。");
                if (!Enum.TryParse(values[22], out AttackDelivery delivery) || !Enum.IsDefined(typeof(AttackDelivery), delivery))
                    throw Error(units, row, mapped[22], "无效攻击方式「" + values[22] + "」。");
                // Validate each row now to preserve Excel coordinates on semantic errors.
                var p = new UnitParameters { unitId = id, displayName = values[1],
                    layer = values[2] == "空" ? MovementLayer.Air : MovementLayer.Ground,
                    armorKind = values[3] == "重" ? ArmorKind.Heavy : ArmorKind.Light,
                    targets = values[11] == "双" ? TargetMask.Both : values[11] == "地" ? TargetMask.Ground : values[11] == "空" ? TargetMask.Air : TargetMask.None,
                    hp = Float(values[4]), armor = Float(values[5]), damage = Float(values[6]), period = Float(values[7]),
                    range = Float(values[8]), speed = Float(values[9]), radius = Float(values[10]),
                    critChance = Float(values[12]), critMultiplier = Float(values[13]),
                    bonusLight = Float(values[14]), bonusHeavy = Float(values[15]), penetration = Float(values[16]),
                    aoeRadius = Float(values[17]), estimatedHits = Float(values[18]), hps = Float(values[19]), functionScore = Float(values[20]),
                    skill = skill, delivery = delivery };
                try { p.Validate(); }
                catch (ArgumentException e) { throw new FormatException("兵种参数 第" + row.Number + "行（" + id + "）：HP/周期需大于0，半径0.18–0.32，暴击率0–1，暴击倍率和估算命中数至少1。 " + e.Message, e); }
                rows.Add(values);
            }
            if (rows.Count == 1) throw new FormatException("兵种参数没有任何有效兵种。");
            if (mapped[21] < 0 || mapped[22] < 0)
                result.Warnings.Add("旧表未提供技能类型/攻击方式：已有兵种沿用SO中的行为配置；新兵种必须补充这两列。");

            var skillHeader = Header(skills, "ID", "unitId", "字段", "field");
            var skillColumns = Columns(skills, skillHeader);
            var idCol = Required(skills, skillHeader, skillColumns, "ID", "unitId");
            var fieldCol = Required(skills, skillHeader, skillColumns, "字段", "field");
            var valueCol = Required(skills, skillHeader, skillColumns, "数值", "value");
            var skillRows = new List<string[]> { new[] { "unitId", "field", "value" } };
            var keys = new HashSet<string>();
            foreach (var row in skills.Rows.Where(r => r.Number > skillHeader.Number))
            {
                if (new[] { idCol, fieldCol, valueCol }.All(c => string.IsNullOrWhiteSpace(Cell(row, c)))) continue;
                var id = Input(skills, row, idCol, "ID"); var field = Input(skills, row, fieldCol, "字段");
                var value = Input(skills, row, valueCol, "数值"); Number(skills, row, valueCol, value);
                if (id != "ALL" && !seen.Contains(id)) throw Error(skills, row, idCol, "未知兵种ID「" + id + "」。");
                if (!keys.Add(id + "/" + field)) throw Error(skills, row, fieldCol, "重复技能键「" + id + "/" + field + "」。");
                // Reuse the same field/range rules as legacy CSV, with the actual cell in the error.
                try { UnitCsvReader.ValidateSkillEntry(id, field, Float(value)); }
                catch (FormatException e) { throw Error(skills, row, valueCol, e.Message); }
                skillRows.Add(new[] { id, field, value });
            }
            foreach (var skillRow in skillRows.Skip(1).Where(r => r[1] == "minRange"))
            {
                var unitRow = rows.Single(r => r[0] == skillRow[0]);
                if (Float(skillRow[2]) > Float(unitRow[8]))
                    throw new FormatException("兵种参数!" + Address(mapped[8], locations[skillRow[0]]) + "：边缘射程小于技能参数中的minRange（" + skillRow[0] + "）。");
            }
            result.UnitsCsv = Csv(rows); result.SkillsCsv = Csv(skillRows);
            try { result.Units = UnitCsvReader.Read(result.UnitsCsv, result.SkillsCsv); }
            catch (Exception e) { throw new FormatException("工作簿跨表校验失败（ALL默认值/技能与射程关系）：" + e.Message, e); }
            foreach (var unit in result.Units)
                if (unit.GetSkillValue("minRange", 0) > unit.range)
                    throw new FormatException("兵种参数 第" + locations[unit.unitId] + "行：最小射程大于边缘射程。");
            return result;
        }

        private static Dictionary<string, Sheet> Load(byte[] bytes)
        {
            var sheets = new Dictionary<string, Sheet>(StringComparer.Ordinal);
            using (var stream = new MemoryStream(bytes))
            using (var reader = ExcelReaderFactory.CreateOpenXmlReader(stream))
            {
                do
                {
                    if (reader.Name != "兵种参数" && reader.Name != "技能参数") continue;
                    var sheet = new Sheet { Name = reader.Name }; sheets.Add(sheet.Name, sheet);
                    var number = 0;
                    while (reader.Read())
                    {
                        number++; var cells = new string[reader.FieldCount];
                        for (var col = 0; col < cells.Length; col++)
                            cells[col] = Convert.ToString(reader.GetValue(col), CultureInfo.InvariantCulture)?.Trim() ?? "";
                        sheet.Rows.Add(new Row { Number = number, Cells = cells });
                    }
                } while (reader.NextResult());
            }
            // ExcelDataReader returns cached formula results. Reject formulas in imported inputs
            // so a stale cached value can never silently become gameplay data.
            using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
            {
                XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                XNamespace rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                var book = Xml(zip, "xl/workbook.xml"); var relationships = Xml(zip, "xl/_rels/workbook.xml.rels");
                foreach (var node in book.Descendants(ns + "sheet"))
                {
                    if (!sheets.TryGetValue((string)node.Attribute("name"), out var sheet)) continue;
                    var id = (string)node.Attribute(rel + "id");
                    var target = relationships.Root.Elements().Single(n => (string)n.Attribute("Id") == id).Attribute("Target").Value;
                    var path = target.StartsWith("/") ? target.TrimStart('/') : new Uri(new Uri("https://xlsx.local/xl/workbook.xml"), target).AbsolutePath.TrimStart('/');
                    foreach (var cell in Xml(zip, path).Descendants(ns + "c"))
                    {
                        var address = (string)cell.Attribute("r");
                        if (cell.Element(ns + "f") != null) sheet.Formulas.Add(address);
                        if ((string)cell.Attribute("t") == "e") sheet.Errors.Add(address);
                    }
                }
            }
            return sheets;
        }
        private static XDocument Xml(ZipArchive zip, string path)
        {
            var entry = zip.GetEntry(path) ?? throw new FormatException("无效xlsx，缺少：" + path);
            using (var stream = entry.Open()) return XDocument.Load(stream);
        }
        private static Row Header(Sheet sheet, string a, string aliasA, string b, string aliasB)
        {
            return sheet.Rows.Take(50).FirstOrDefault(r => (r.Cells.Contains(a) || r.Cells.Contains(aliasA)) &&
                (r.Cells.Contains(b) || r.Cells.Contains(aliasB))) ?? throw new FormatException(sheet.Name + "：前50行未找到字段表头。");
        }
        private static Dictionary<string, int> Columns(Sheet sheet, Row header)
        {
            var columns = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < header.Cells.Length; i++)
            {
                var name = header.Cells[i]; if (name.Length == 0) continue;
                if (columns.ContainsKey(name)) throw Error(sheet, header, i, "重复列名「" + name + "」。");
                columns.Add(name, i);
            }
            return columns;
        }
        private static int Column(Dictionary<string, int> columns, string name, string alias)
        { return columns.TryGetValue(name, out var col) ? col : columns.TryGetValue(alias, out col) ? col : -1; }
        private static int Required(Sheet sheet, Row header, Dictionary<string, int> cols, string name, string alias)
        { var col = Column(cols, name, alias); if (col < 0) throw new FormatException(sheet.Name + " 第" + header.Number + "行缺少列「" + name + "」。"); return col; }
        private static string Cell(Row row, int col) => col >= 0 && col < row.Cells.Length ? row.Cells[col] : "";
        private static string Input(Sheet sheet, Row row, int col, string name)
        {
            var address = Address(col, row.Number);
            if (sheet.Formulas.Contains(address)) throw Error(sheet, row, col, "输入列「" + name + "」不接受公式，请填最终数值；分析公式列不受影响。");
            if (sheet.Errors.Contains(address)) throw Error(sheet, row, col, "单元格包含Excel错误值。");
            var value = Cell(row, col); if (value.Length == 0) throw Error(sheet, row, col, "必填列「" + name + "」为空。");
            return value;
        }
        private static void Number(Sheet sheet, Row row, int col, string text)
        {
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ||
                float.IsNaN(n) || float.IsInfinity(n) || n < 0) throw Error(sheet, row, col, "需要有限的非负数值，实际为「" + text + "」。");
        }
        private static float Float(string text) => float.Parse(text, CultureInfo.InvariantCulture);
        private static void RequireEnum(Sheet sheet, Row row, int col, string text, params string[] allowed)
        { if (!allowed.Contains(text)) throw Error(sheet, row, col, "可用值：" + string.Join("/", allowed) + "，实际为「" + text + "」。"); }
        private static FormatException Error(Sheet sheet, Row row, int col, string message)
            => new FormatException(sheet.Name + "!" + Address(col, row.Number) + "（第" + row.Number + "行）：" + message);
        private static string Address(int col, int row)
        { var label = ""; for (var n = col + 1; n > 0; n = (n - 1) / 26) label = (char)('A' + (n - 1) % 26) + label; return label + row; }
        private static string Csv(IEnumerable<string[]> rows)
            => string.Join("\n", rows.Select(r => string.Join(",", r.Select(v =>
                v.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? v : "\"" + v.Replace("\"", "\"\"") + "\"")))) + "\n";
    }
}
