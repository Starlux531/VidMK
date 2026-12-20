using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VidMK {
    internal sealed class Rankings {
        const int MaxRows=10;
        double innerWidth,innerHeight;
        int visible=5;
        readonly Grid header;
        readonly Grid[] rows=new Grid[MaxRows];
        readonly TextBlock[,] cells=new TextBlock[MaxRows,3];
        readonly Line[] rules=new Line[MaxRows];
        IList<GpuApp> apps;
        GpuApp focus;
        Skin skin;
        public Rankings(StackPanel root,Grid head) {
            header=head;
            for(int i=0;i<MaxRows;i++) {
                var row=rows[i]=new Grid();
                for(int col=0;col<3;col++) {
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    var t=cells[i,col]=new TextBlock {FontSize=13,VerticalAlignment=VerticalAlignment.Center,
                        TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,
                        TextAlignment=col==0?TextAlignment.Left:TextAlignment.Right};
                    Grid.SetColumn(t,col);row.Children.Add(t);
                }
                var line=rules[i]=new Line{X1=0,X2=1,StrokeThickness=1,Stretch=Stretch.Fill,Height=1};
                Grid.SetColumnSpan(line,3);
                row.Children.Add(line);root.Children.Add(row);
            }
        }
        public void Layout(double width,double height) {
            innerWidth=width;innerHeight=height;
            visible=RowCount();
            bool tight=height<145;
            header.Height=tight?18:21;
            header.Margin=new Thickness(0,0,0,tight?1:4);
            double padding=Math.Max(4,Math.Min(46,(height-128)*.23));
            double step=Math.Min(50,Math.Floor((height-padding-(tight?19:25))/visible));
            double second=width<235?46:60,third=width<235?48:66;
            for(int i=-1;i<MaxRows;i++) {
                var row=i<0?header:rows[i];
                row.ColumnDefinitions[1].Width=new GridLength(second);
                row.ColumnDefinitions[2].Width=new GridLength(third);
                if(i<0)continue;
                row.Visibility=i<visible?Visibility.Visible:Visibility.Collapsed;
                row.Height=step;
                for(int j=0;j<3;j++)cells[i,j].FontSize=width<230||tight?12:step>=36?14:13;
            }
        }
        int RowCount() {
            int capacity=Math.Min(MaxRows,(int)((innerHeight-52)/30));
            return Math.Max(5,Math.Min(capacity,apps==null?0:apps.Count));
        }
        public void Use(Skin s) {
            skin=s;
            var id=s.Id;
            for(int i=0;i<MaxRows;i++) {
                var line=rules[i];
                line.VerticalAlignment=id==Look.Press?VerticalAlignment.Top:VerticalAlignment.Bottom;
                line.Stroke=id==Look.Phosphor?Skin.Paint("295C3B"):skin.Hair;
                line.StrokeDashArray=id==Look.Plan?new DoubleCollection{4,2}:id==Look.Phosphor?new DoubleCollection{1,2}:null;
                line.Visibility=id==Look.Plan||id==Look.Press||id==Look.Phosphor||id==Look.Rouge&&i==0?Visibility.Visible:Visibility.Collapsed;
                if(id==Look.Rouge) line.VerticalAlignment=VerticalAlignment.Top;
            }
            Show(apps,focus);
        }
        public void Show(IList<GpuApp> list,GpuApp selection) {
            apps=list;focus=selection;
            if(visible!=RowCount())Layout(innerWidth,innerHeight);
            int count=apps==null?0:Math.Min(MaxRows,apps.Count);
            for(int i=0;i<MaxRows;i++) {
                var a=i<count?apps[i]:null;
                bool selected=a!=null && focus!=null && a.Pid==focus.Pid && a.Name==focus.Name;
                var row=rows[i];
                bool tint=i==0 && skin.Id!=Look.Aqua && skin.Id!=Look.Pine && skin.Id!=Look.Press;
                row.Background=i==0 && skin.Id==Look.Phosphor?skin.Well:Brushes.Transparent;
                for(int j=0;j<3;j++) {
                    cells[i,j].Foreground=tint?skin.Tone:skin.Ink;
                    cells[i,j].FontWeight=((j==0&&(selected||i==0))||(skin.Id==Look.Press&&i==0))?FontWeights.DemiBold:FontWeights.Normal;
                }
                Set(i,0,a==null?(i==0?"暂无进程数据":""):(selected?"▸ ":"")+a.Name);
                Set(i,1,a==null?"":a.Dedicated.ToString("F0"));
                Set(i,2,a==null?"":a.Shared.ToString("F0"));
                row.ToolTip=a==null?null:a.ToString();
            }
        }
        void Set(int i,int col,string value) {
            if(cells[i,col].Text!=value) cells[i,col].Text=value;
        }
    }
}
