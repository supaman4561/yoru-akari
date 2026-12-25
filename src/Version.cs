// 自動ビルドのときは、リリース番号の入った内容に置き換わる(.github/workflows/build.yml)
[assembly: System.Reflection.AssemblyVersion(YoruAkari.AppVersion.Current)]
[assembly: System.Reflection.AssemblyTitle("夜あかり")]

namespace YoruAkari
{
    public static class AppVersion { public const string Current = "1.2.0"; }
}
