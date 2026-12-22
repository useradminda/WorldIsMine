using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

/// <summary>合并保存过程中的重复文件事件，在编辑器主线程逐个导出发生变化的工作簿。</summary>
public static class WatchConfigProcess
{
    private static readonly Dictionary<string, DateTime> Pending = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    private static FileSystemWatcher watcher;
    private static ExcelLocalSO so;

    /// <summary>监听配置目录的写入和名称变化，避免读取文件时重复触发导出。</summary>
    [InitializeOnLoadMethod]
    private static void Init()
    {
        if (watcher != null) return;
        Directory.CreateDirectory(ExportExcel.ImportExcelPath);
        watcher = new FileSystemWatcher(ExportExcel.ImportExcelPath, "*.xlsx")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
        };
        watcher.Changed += OnDataTableChanged;
        watcher.Created += OnDataTableChanged;
        watcher.Deleted += OnDataTableChanged;
        watcher.Renamed += OnDataTableChanged;
        watcher.EnableRaisingEvents = true;
        EditorApplication.update += OnUpdate;
        AssemblyReloadEvents.beforeAssemblyReload += StopWatching;
    }

    /// <summary>脚本重载前释放目录监听句柄。</summary>
    private static void StopWatching()
    {
        watcher.Dispose();
        EditorApplication.update -= OnUpdate;
        AssemblyReloadEvents.beforeAssemblyReload -= StopWatching;
    }

    /// <summary>跳过临时文件，等工作簿保存完成后再根据文件最终状态决定导出或删除。</summary>
    private static void QueueWorkbook(string name)
    {
        if (!name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || name.Contains("$")) return;
        lock (Pending)
        {
            Pending[name] = DateTime.UtcNow.AddMilliseconds(500);
        }
    }

    /// <summary>只在监听线程收集文件名，重命名时同时处理旧名称和新名称。</summary>
    private static void OnDataTableChanged(object sender, FileSystemEventArgs e)
    {
        if (e is RenamedEventArgs renamed)
            QueueWorkbook(renamed.OldName);
        QueueWorkbook(e.Name);
    }

    /// <summary>批量取走已结束写入的工作簿，导出期间收到的新事件留到下一轮处理。</summary>
    private static void OnUpdate()
    {
        string[] ready;
        lock (Pending)
        {
            if (Pending.Count == 0) return;
            DateTime now = DateTime.UtcNow;
            ready = Pending.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToArray();
            foreach (string name in ready)
                Pending.Remove(name);
        }
        if (ready.Length > 0)
            ProcessWorkbooks(ready);
    }

    /// <summary>手动重新导出目录内的全部工作簿，使用与自动监听相同的校验和合并规则。</summary>
    public static void ExportAll()
    {
        ProcessWorkbooks(Directory.GetFiles(ExportExcel.ImportExcelPath, "*.xlsx")
            .Select(Path.GetFileName).Where(name => !name.Contains("$")));
    }

    /// <summary>保存本批导出记录并统一刷新资源，避免每个分表触发一次资源导入。</summary>
    private static void ProcessWorkbooks(IEnumerable<string> names)
    {
        if (so == null)
        {
            ExcelLocalSoTool.CreateExcelSo();
            so = AssetDatabase.LoadAssetAtPath<ExcelLocalSO>("Assets/Editor/ExcelTools/ExcelSetting.asset");
        }

        bool changed = false;
        foreach (string name in names)
        {
            if (File.Exists(Path.Combine(ExportExcel.ImportExcelPath, name)))
                changed |= ExportExcel.ExportExcelData(name, so);
            else if (so.SearchSoInfo(name) != null)
            {
                ExportExcel.DelExcelData(name, so);
                changed = true;
            }
        }

        if (!changed) return;
        EditorUtility.SetDirty(so);
        AssetDatabase.SaveAssetIfDirty(so);
        AssetDatabase.Refresh();
    }
}
