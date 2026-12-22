using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.CSharp;
using Newtonsoft.Json;
using OfficeOpenXml;
using UnityEngine;

/// <summary>在编辑器中按工作簿导出配置，同名前缀的工作表共用一份数据和类型定义。</summary>
public static class ExportExcel
{
    public static string ImportExcelPath = Application.dataPath + "/../Excels/";
    public static string ExportJsonPath = Application.streamingAssetsPath + "/JsonData/";
    public static string ExportCSPath = Application.dataPath + "/Scripts/ExcelExportCs/";
    public static string CSTempleteFilePath = Application.dataPath + "/Editor/ExcelTools/ConfigTemplete.txt";

    /// <summary>暂存同一配置类型的表头、合并行及每个编号首次出现的位置。</summary>
    private sealed class SheetGroup
    {
        public string Name;
        public string FirstSheet;
        public string[] Fields;
        public string[] Types;
        public readonly List<Dictionary<string, object>> Rows = new List<Dictionary<string, object>>();
        public readonly Dictionary<int, string> IdLocations = new Dictionary<int, string>();
    }

    /// <summary>先校验整个工作簿，再更新合并文件和导出记录，避免后面的分表报错时写入半份配置。</summary>
    public static bool ExportExcelData(string excelName, ExcelLocalSO so)
    {
        try
        {
            string path = Path.Combine(ImportExcelPath, excelName);
            var groups = new Dictionary<string, SheetGroup>(StringComparer.OrdinalIgnoreCase);
            using (var package = new ExcelPackage(new FileInfo(path)))
            using (var provider = new CSharpCodeProvider())
            {
                foreach (ExcelWorksheet sheet in package.Workbook.Worksheets)
                {
                    ReadSheet(sheet, groups, provider);
                }
            }

            if (groups.Count == 0)
                throw new InvalidDataException("工作簿没有可导出的工作表。");

            string template = File.ReadAllText(CSTempleteFilePath);
            var files = new Dictionary<string, string>();
            foreach (SheetGroup group in groups.Values)
            {
                SoInfo owner = FindOtherOwner(so, excelName, group.Name);
                if (owner != null)
                    throw new InvalidDataException($"{group.Name} 已由 {owner.ExcelName} 导出，同组分表应放在同一个工作簿。");

                string fields = string.Concat(group.Fields.Select((field, i) => $"public {group.Types[i]} {field};\n\t"));
                files.Add(Path.Combine(ExportCSPath, group.Name + ".cs"),
                    template.Replace("#ClassName#", group.Name).Replace("#propField#", fields));
                files.Add(Path.Combine(ExportJsonPath, group.Name + ".json"), JsonConvert.SerializeObject(group.Rows));
            }

            Directory.CreateDirectory(ExportJsonPath);
            Directory.CreateDirectory(ExportCSPath);
            foreach (var file in files)
            {
                // 模板和已签入脚本的换行符可能不同，避免仅修改数据就触发脚本重编译。
                if (File.Exists(file.Key))
                {
                    string current = File.ReadAllText(file.Key);
                    if (current == file.Value || (file.Key.EndsWith(".cs", StringComparison.Ordinal)
                        && current.Replace("\r\n", "\n") == file.Value.Replace("\r\n", "\n")))
                        continue;
                }
                File.WriteAllText(file.Key, file.Value);
            }

            UpdateOutputs(excelName, so, groups.Keys);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"导出 {excelName} 失败，{ex.Message}");
            return false;
        }
    }

    /// <summary>以首个下划线前的名称分组，按工作表顺序追加第 4 行起的数据。</summary>
    private static void ReadSheet(ExcelWorksheet sheet, Dictionary<string, SheetGroup> groups, CSharpCodeProvider provider)
    {
        string name = sheet.Name.Split('_')[0];
        if (!provider.IsValidIdentifier(name) || name.StartsWith("@"))
            throw new InvalidDataException($"工作表 {sheet.Name} 的前缀不是有效的配置类名。");
        if (sheet.Dimension == null || sheet.Dimension.End.Row < 2)
            throw new InvalidDataException($"工作表 {sheet.Name} 缺少字段名或字段类型行。");

        int columns = sheet.Dimension.End.Column;
        bool first = !groups.TryGetValue(name, out SheetGroup group);
        if (first)
        {
            group = new SheetGroup
            {
                Name = name, FirstSheet = sheet.Name,
                Fields = new string[columns], Types = new string[columns]
            };
            groups.Add(name, group);
        }
        else if (name != group.Name || columns != group.Fields.Length)
        {
            throw new InvalidDataException($"{sheet.Name} 与 {group.FirstSheet} 的前缀大小写或字段数量不一致。");
        }

        var seen = new HashSet<string>();
        for (int i = 0; i < columns; i++)
        {
            string field = sheet.Cells[1, i + 1].Text.Trim();
            string type = sheet.Cells[2, i + 1].Text.Trim();
            if (!provider.IsValidIdentifier(field) || field.StartsWith("@") || field == name || !seen.Add(field))
                throw new InvalidDataException($"{sheet.Name} 第 {i + 1} 列字段名为空、无效或重复（{field}）。");
            if (type != "int" && type != "float" && type != "string"
                && type != "int[]" && type != "float[]" && type != "string[]")
                throw new InvalidDataException($"{sheet.Name} 第 {i + 1} 列字段 {field} 的类型无效（{type}）。");

            if (first)
            {
                group.Fields[i] = field;
                group.Types[i] = type;
            }
            else if (group.Fields[i] != field || group.Types[i] != type)
            {
                throw new InvalidDataException($"{sheet.Name} 第 {i + 1} 列为 {field} ({type})，" +
                    $"应与 {group.FirstSheet} 的 {group.Fields[i]} ({group.Types[i]}) 一致。");
            }
        }

        int idIndex = Array.IndexOf(group.Fields, "id");
        if (idIndex < 0 || group.Types[idIndex] != "int")
            throw new InvalidDataException($"{sheet.Name} 缺少 int 类型的 id 字段。");

        int lastRow = sheet.Dimension.End.Row;
        for (int row = 4; row <= lastRow; row++)
        {
            ReadRow(sheet, row, idIndex, group);
        }
    }

    /// <summary>忽略纯空行，检查有效行的编号和字段值，并在冲突时报告两处来源。</summary>
    private static void ReadRow(ExcelWorksheet sheet, int row, int idIndex, SheetGroup group)
    {
        var idCell = sheet.Cells[row, idIndex + 1];
        string idText = Convert.ToString(idCell.Value, CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(idText))
        {
            for (int col = 1; col <= group.Fields.Length; col++)
            {
                if (!string.IsNullOrWhiteSpace(sheet.Cells[row, col].Value?.ToString()))
                    throw new InvalidDataException($"{sheet.Name}!{idCell.Address} 缺少 id。");
            }
            return;
        }

        string location = $"{sheet.Name}!{idCell.Address}";
        if (!int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
            throw new InvalidDataException($"{location} 的 id 必须是整数（{idText}）。");
        if (group.IdLocations.TryGetValue(id, out string previous))
            throw new InvalidDataException($"id {id} 重复，分别位于 {previous} 和 {location}。");
        group.IdLocations.Add(id, location);

        var data = new Dictionary<string, object>();
        for (int i = 0; i < group.Fields.Length; i++)
        {
            var cell = sheet.Cells[row, i + 1];
            try
            {
                data.Add(group.Fields[i], i == idIndex ? id : ConvertValue(cell.Value, group.Types[i]));
            }
            catch (Exception ex)
            {
                throw new InvalidDataException($"{sheet.Name}!{cell.Address} 字段 {group.Fields[i]} " +
                    $"无法转换为 {group.Types[i]}（{cell.Value}）。", ex);
            }
        }
        group.Rows.Add(data);
    }

    /// <summary>按配置表声明转换单元格，沿用英文逗号分隔的数组格式。</summary>
    private static object ConvertValue(object value, string type)
    {
        var culture = CultureInfo.InvariantCulture;
        string text = Convert.ToString(value, culture);
        // 空数值沿用旧导表工具的整型零，避免现有 JSON 出现无意义的格式变更。
        if (text.Length == 0 && (type == "int" || type == "float")) return 0;
        switch (type)
        {
            case "int": return Convert.ToInt32(value, culture);
            case "float": return Convert.ToSingle(value, culture);
            case "string": return text;
            case "string[]": return text.Split(',');
            case "int[]": return text.Length == 0 ? Array.Empty<int>() : text.Split(',').Select(s => int.Parse(s, culture)).ToArray();
            case "float[]": return text.Length == 0 ? Array.Empty<float>() : text.Split(',').Select(s => float.Parse(s, culture)).ToArray();
            default: throw new InvalidDataException($"未知的配置类型 {type}。");
        }
    }

    /// <summary>避免不同工作簿覆盖或误删同名配置文件。</summary>
    private static SoInfo FindOtherOwner(ExcelLocalSO so, string excelName, string name)
    {
        return so?.ExcelCatchInfoList.Find(info =>
            !string.Equals(info.ExcelName, excelName, StringComparison.OrdinalIgnoreCase)
            && info.SheetNameList.Contains(name, StringComparer.OrdinalIgnoreCase)
            && File.Exists(Path.Combine(ImportExcelPath, info.ExcelName)));
    }

    /// <summary>仅登记合并后的名称，清理已经不属于本工作簿的旧导出文件。</summary>
    private static void UpdateOutputs(string excelName, ExcelLocalSO so, ICollection<string> names)
    {
        if (so == null) return;

        SoInfo info = so.SearchSoInfo(excelName);
        if (info != null)
        {
            foreach (string oldName in info.SheetNameList)
            {
                if (names.Contains(oldName, StringComparer.OrdinalIgnoreCase) || FindOtherOwner(so, excelName, oldName) != null)
                    continue;

                File.Delete(Path.Combine(ExportCSPath, oldName + ".cs"));
                File.Delete(Path.Combine(ExportJsonPath, oldName + ".json"));
            }
            info.SheetNameList.Clear();
        }

        if (names.Count == 0)
            so.DelSoInfo(excelName);
        foreach (string name in names)
            so.AddSoInfo(excelName, name);
    }

    /// <summary>工作簿被删除时按已记录的合并名称移除对应输出。</summary>
    public static void DelExcelData(string excelName, ExcelLocalSO so)
    {
        UpdateOutputs(excelName, so, Array.Empty<string>());
    }
}
