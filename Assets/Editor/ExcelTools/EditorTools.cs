using UnityEditor;

/// <summary>提供配置表的手动全量导出入口。</summary>
public static class EditorTools
{
    /// <summary>按当前工作簿和分表内容重新生成所有配置。</summary>
    [MenuItem("导出/重新导出所有表格")]
    public static void Ex()
    {
        WatchConfigProcess.ExportAll();
    }
}
