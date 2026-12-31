using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;

namespace VidMK {
    // Keep the original UI text as keys. Process names, hardware strings and user data
    // never pass through the catalog, even if they happen to match a translated string.
    internal static class L {
        internal sealed class Locale {
            public string Code {get;private set;}
            public string Name {get;private set;}
            public string Short {get;private set;}
            public Locale(string code,string name,string tag) {Code=code;Name=name;Short=tag;}
        }
        internal static readonly Locale[] All={
            new Locale("zh-CN","简体中文","简"),new Locale("zh-TW","繁體中文","繁"),
            new Locale("en","English","EN"),new Locale("ja","日本語","JA"),new Locale("ko","한국어","KO"),
            new Locale("de","Deutsch","DE"),new Locale("fr","Français","FR"),new Locale("es","Español","ES"),
            new Locale("pt-BR","Português (Brasil)","PT"),new Locale("it","Italiano","IT"),
            new Locale("ru","Русский","RU"),new Locale("pl","Polski","PL"),new Locale("tr","Türkçe","TR"),
            new Locale("id","Bahasa Indonesia","ID"),new Locale("vi","Tiếng Việt","VI"),new Locale("th","ไทย","TH"),
            new Locale("nl","Nederlands","NL"),new Locale("uk","Українська","UK")
        };
        static readonly Dictionary<string,string[]> table=new Dictionary<string,string[]>(StringComparer.Ordinal);
        internal static int Index=Match(CultureInfo.CurrentUICulture.Name);
        public static string Code {get{return All[Index].Code;}}
        static L() {
            foreach(string file in new[]{"labels.tsv","actions.tsv","monitor.tsv"}) {
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
                using(var reader=new StreamReader(stream)) {
                    string line;
                    while((line=reader.ReadLine())!=null) {
                        if(line.Length==0)continue;
                        var fields=line.Replace("\\n","\n").Split('\t');
                        if(fields.Length!=All.Length || fields.Any(String.IsNullOrEmpty))
                            throw new InvalidDataException(file+" · "+fields[0]);
                        table.Add(fields[0],fields);
                    }
                }
            }
        }
        internal static int Match(string name) {
            name=(name??"").ToLowerInvariant();
            if(name.StartsWith("zh-") || name=="zh")
                return name.Contains("hant") || name=="zh-tw" || name=="zh-hk" || name=="zh-mo" ? 1 : 0;
            int i=Array.FindIndex(All,x=>x.Code.Split('-')[0]==name.Split('-')[0]);
            return i<0?2:i;
        }
        internal static void Load(string folder) {
#if PROBE
            Index=0;
#else
            Index=Match(CultureInfo.CurrentUICulture.Name);
#endif
            try {
                var file=Path.Combine(folder,"language.txt");
                if(!File.Exists(file))return;
                var code=File.ReadAllText(file).Trim();
                int saved=Array.FindIndex(All,x=>x.Code==code);
                if(saved>=0)Index=saved;
            } catch(IOException){} catch(UnauthorizedAccessException){}
        }
        public static string T(string key) {
            string[] row;
            if(table.TryGetValue(key,out row))return row[Index];
#if PROBE
            throw new InvalidDataException("Untranslated VidMK key: ["+key+"]");
#else
            return key;
#endif
        }
        public static string F(string key,params object[] args) { return String.Format(T(key),args); }
#if PROBE
        internal static IEnumerable<string[]> Catalog {get{return table.Values;}}
#endif
    }

    internal partial class Panel {
        readonly List<Action> staticLabels=new List<Action>();
        void BindLabel(DependencyObject element,DependencyProperty property) {
            string source=element.ReadLocalValue(property) as string;
            if(source==null || !source.Any(c=>c>='\u4e00' && c<='\u9fff'))return;
            string key=source.Trim();
            staticLabels.Add(()=>element.SetValue(property,source.Replace(key,L.T(key))));
        }
        void CaptureLabels(DependencyObject parent) {
            if(parent is TextBlock) BindLabel(parent,TextBlock.TextProperty);
            if(parent is ContentControl) BindLabel(parent,ContentControl.ContentProperty);
            if(parent is FrameworkElement) {
                BindLabel(parent,FrameworkElement.ToolTipProperty);
                BindLabel(parent,AutomationProperties.NameProperty);
            }
            foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())CaptureLabels(child);
        }
        void LocalizeWindow() {
            Window.Language=XmlLanguage.GetLanguage(L.Code);
            foreach(var update in staticLabels)update();
            Get<ComboBox>("Language").ToolTip=L.T("语言")+" · "+L.All[L.Index].Name;
        }
        void SetupLanguage() {
            CaptureLabels(Window);
            LocalizeWindow();
            var picker=Get<ComboBox>("Language");
            picker.ItemsSource=L.All;
            picker.SelectedIndex=L.Index;
            picker.SelectionChanged+=(sender,e)=>{
                if(picker.SelectedIndex<0 || picker.SelectedIndex==L.Index)return;
                L.Index=picker.SelectedIndex;
                LocalizeWindow();
                // Refresh selection templates as well as the open menu without changing the theme.
                foreach(var theme in Skin.All)theme.Translate();
                ramCard.Use(currentSkin);videoCard.Use(currentSkin);
                ApplyActions(currentSkin);
                ranking.Use(currentSkin);
                RefreshActionLanguage();
                Status(busy && activeRelease.HasValue?
                    Get<TextBlock>(activeRelease.Value?"StrongLabel":"GentleLabel").Text:L.T("就绪 · 每 250 毫秒采样"),"");
                RefreshMonitorLanguage();
                NoticeHeading();
                LayoutSkin();
                try {
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder,"language.txt"),L.Code);
                } catch(Exception ex) { Status(L.T("本次外观已切换，未能保存"),ex.Message); }
            };
        }
    }
}
