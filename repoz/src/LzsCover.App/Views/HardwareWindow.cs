namespace LzsCover.App.Views;

using System.Windows;
using LzsCover.Core.IO;
using System.IO;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LzsCover.Core.Domain;
using LzsCover.Core.Algorithms;

/// <summary>Clock-by-clock algorithmic model of the two layers and framing from lesson 2.</summary>
public sealed class HardwareWindow : Window
{
    private static Brush Glass(byte alpha, byte level)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha,level,level,level));
        brush.Freeze();
        return brush;
    }
    private static readonly Brush Ink=Glass(246,31), DarkThemeEdge=Glass(215,255), LightThemeEdge=Glass(255,173),
        Muted=Glass(180,78), Low=Glass(150,100);

    private static readonly Brush One = Brushes.Crimson, Zero = Brushes.RoyalBlue, Transition = Brushes.DarkOrange;
    private readonly TextBlock withLink=new(), withoutLink=new();
    private CoverageMatrix matrix;
    private readonly Grid board = new();
    private readonly TextBlock caption = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8), FontSize = 15 };
    private readonly TextBlock output = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8) };
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private List<SignalFrame> frames = new();
    private bool connected = true;

    private readonly Button link = new() { Margin=new Thickness(3) };
    private int position;
    private readonly ComboBox rowInput = Dimension("Число строк");
    private readonly ComboBox columnInput = Dimension("Число столбцов");
    private bool dark;
    private static readonly Brush Night=Glass(210,38), NightRim=Glass(140,75), NightOff=Glass(195,24);
    private Brush Rim => dark ? DarkThemeEdge : LightThemeEdge;
    private Brush Panel => dark ? Night : Brushes.White;
    private Brush TextInk => dark ? Brushes.White : Ink;
    private Brush Secondary => dark ? Brushes.Gainsboro : Muted;
    private readonly Slider density = new() { Minimum=5, Maximum=95, Value=35, TickFrequency=5,
        IsSnapToTickEnabled=true, Width=78, VerticalAlignment=VerticalAlignment.Center,
        ToolTip="Вероятность единицы. При пустом столбце добавляется одна единица." };

    private static ComboBox Dimension(string hint) => new() {
        Width=51, Height=34, ItemsSource=Enumerable.Range(1,9).ToArray(), ToolTip=hint,
        FontSize=15, FontWeight=FontWeights.SemiBold, VerticalAlignment=VerticalAlignment.Center };

    private void Generate()
    {
        int rows=rowInput.SelectedIndex+1, columns=columnInput.SelectedIndex+1;
        matrix=MatrixGenerator.GenerateRandom(rows, columns, density.Value / 100, MatrixGenerator.CreateSeed());
        Reset();
        caption.Text=$"Сгенерирована матрица {rows} × {columns}. Нажмите «Выполнить» для запуска поиска.";
    }

    public HardwareWindow(CoverageMatrix input)
    {
        FontFamily=(FontFamily)FindResource("UiFont");
        matrix = input;
        Title = "Логико-запоминающая среда для поиска минимального покрытия";
        Width = 1240; Height = 830; MinWidth = 720; MinHeight = 610;
        // Keep the ICO decoder available so WPF can pick both DPI-specific window icons.
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/Images/logic.ico"));
        var shell = new Grid { ClipToBounds=true };
        shell.Children.Add(new Border { Margin=new Thickness(-24), Effect=new BlurEffect { Radius=20 },
            Background=new ImageBrush(new BitmapImage(new Uri("pack://application:,,,/Assets/Images/silk-background.png")))
            { Stretch=Stretch.UniformToFill, Viewbox=new Rect(0,0,1,.82) } });
        var tint=new Border { IsHitTestVisible=false };
        tint.SetResourceReference(Border.BackgroundProperty,"BackdropTintBrush");
        shell.Children.Add(tint);
        SetResourceReference(ForegroundProperty,"InkBrush");
        var root = new DockPanel { Margin=new Thickness(20) };
        shell.Children.Add(root);
        var toolbar=new Grid();
        Grid.SetIsSharedSizeScope(toolbar,true);
        toolbar.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
        toolbar.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
        Grid ToolbarRow(int index)
        {
            var row=new Grid {Margin=new Thickness(0,1,0,1)};
            Grid.SetRow(row,index);
            toolbar.Children.Add(row);
            return row;
        }
        var topRow=ToolbarRow(0);
        var bottom=ToolbarRow(1);
        void Place(Grid row,FrameworkElement item,bool stretch=true)
        {
            if(stretch)
            {
                item.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                item.MinWidth=item.DesiredSize.Width-item.Margin.Left-item.Margin.Right;
            }
            Grid.SetColumn(item,row.ColumnDefinitions.Count);
            var column=new ColumnDefinition {Width=stretch?new GridLength(1,GridUnitType.Star):GridLength.Auto};
            if(row.ColumnDefinitions.Count==0)
            {
                column.SharedSizeGroup="FirstControl";
                column.MinWidth=210;
            }
            row.ColumnDefinitions.Add(column);
            row.Children.Add(item);
        }
        var options = new StackPanel { Orientation=Orientation.Horizontal };
        StyleButton(link);
        Place(bottom,link,false);
        void StyleButton(Button b)
        {
            b.Style=(Style)FindResource("HardwareButton");

            b.Height=34; b.FontSize=13; b.FontFamily=FontFamily;
            b.Padding=new Thickness(9,0,9,0);
        }
        Border Card(UIElement child)
        {
            var card=new Border { Child=child, CornerRadius=new CornerRadius(20),
                BorderThickness=new Thickness(1), Margin=new Thickness(4), Padding=new Thickness(12) };
            card.SetResourceReference(Border.BackgroundProperty,"GlassSurfaceBrush");
            card.SetResourceReference(Border.BorderBrushProperty,"GlassBorderBrush");
            return card;
        }
        Button execute=null!;
        void Add(string label, Action action, bool primary=false)
        {
            var icon=label switch {
                "Выполнить"=>"\uE768", "Контрпример"=>"\uE8A5", "Вставить"=>"\uE77F",
                "Импорт"=>"\uE8E5", "Сначала"=>"\uE72C", "Назад"=>"\uE892",
                "Шаг →"=>"\uE893", "Пуск / пауза"=>"\uE769", _=>"\uE946" };
            var content=new StackPanel { Orientation=Orientation.Horizontal };
            content.Children.Add(new TextBlock { Text=icon, FontFamily=new FontFamily("Segoe MDL2 Assets"), FontSize=13, VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,7,0) });
            content.Children.Add(new TextBlock { Text=label.Replace("Шаг →","Шаг"),FontSize=13, VerticalAlignment=VerticalAlignment.Center });
            var b=new Button { Content=content,Padding=new Thickness(12,8,12,8), Margin=new Thickness(3), Style=(Style)FindResource(primary?"PrimaryButton":"GhostButton") };
            System.Windows.Automation.AutomationProperties.SetName(b,label);
            StyleButton(b);
            b.Click+=(_,_)=>action();
            if(primary)
            {
                execute=b;
                Place(topRow,b,false);
                Place(topRow,options,false);
            }
            else Place(label=="Руководство пользователя"?topRow:bottom,b,true);
        }
        Add("Выполнить", ()=>{Reset(); if(frames.Count>1)timer.Start();},true);
        Add("Контрпример",()=>{matrix=SignalModel.Example;Reset();});
        Add("Вставить",()=>LoadText(()=>Clipboard.GetText()));
        Add("Импорт",()=> {
            var dialog=new Microsoft.Win32.OpenFileDialog();
            if(dialog.ShowDialog(this)==true) LoadText(()=>File.ReadAllText(dialog.FileName));
        });
        Add("Сначала",()=>{timer.Stop();position=0;Draw();});
        Add("Назад",()=>{timer.Stop();position=Math.Max(0,position-1);Draw();});
        Add("Шаг →",()=>{timer.Stop();Next();});
        Add("Пуск / пауза",()=>{if(timer.IsEnabled)timer.Stop();else if(frames.Count>1){if(position==frames.Count-1)position=0;Draw();timer.Start();}});
        Add("Функции выводов",()=>new FunctionsWindow { Owner=this }.ShowDialog());
        void OpenGuide()
        {
            timer.Stop();
            new UserGuideWindow {Owner=this}.ShowDialog();
        }
        Add("Руководство пользователя",OpenGuide);
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.F1){e.Handled=true;OpenGuide();}};
        var header=new StackPanel();

        TextBlock Label(string value) => new() { Text=value, Margin=new Thickness(7,0,7,0), VerticalAlignment=VerticalAlignment.Center };
        Border DimensionBlock(string title, ComboBox input)
        {
            var group=new StackPanel {Orientation=Orientation.Horizontal};
            group.Children.Add(Label(title));
            group.Children.Add(input);
            var box=new Border {Child=group,CornerRadius=new CornerRadius(17),
                Margin=new Thickness(3,0,3,0),VerticalAlignment=VerticalAlignment.Center};
            options.Children.Add(box);
            return box;
        }
        var rowsBox=DimensionBlock("Строки",rowInput);
        var columnsBox=DimensionBlock("Столбцы",columnInput);
        options.Children.Add(Label("Плотность единиц"));
        density.Style=(Style)FindResource("DensitySlider");
        options.Children.Add(density);
        var percent=Label("35 %");
        density.ValueChanged+=(_,_)=>percent.Text=$"{density.Value:0} %";
        options.Children.Add(percent);
        var generate=new Button {Content="Сгенерировать", Style=(Style)FindResource("GhostButton"),Margin=new Thickness(3)};
        generate.Click+=(_,_)=>Generate();
        StyleButton(generate); options.Children.Add(generate);
        percent.Width=38;
        var theme=new Button { Style=(Style)FindResource("GhostButton"),Margin=new Thickness(3) };
        dark=((SolidColorBrush)FindResource("InkBrush")).Color.R>128;
        void ThemeLabel()
        {
            theme.Content=dark?"☀  Светлая тема":"◐  Тёмная тема";
            execute.Background=dark?Brushes.White:Brushes.Black;
            execute.Foreground=dark?Brushes.Black:Brushes.White;
            foreach(var input in new[]{rowInput,columnInput})
            {
                input.Foreground=execute.Background;
                
                input.Resources["InkBrush"]=execute.Background;
                input.Resources["LineBrush"]=dark?(Brush)FindResource("LineBrush"):Brushes.Gainsboro;
                input.Resources["MutedBrush"]=dark?Brushes.White:Brushes.DimGray;
                input.Resources["TraceHoverBrush"]=dark?Brushes.DarkSlateGray:Brushes.WhiteSmoke;
                input.Resources["TraceSelectionBrush"]=dark?Brushes.DimGray:Brushes.Gainsboro;
            }
            foreach(var box in new[]{rowsBox,columnsBox})
            {
                box.Background=dark?(Brush)FindResource("SurfaceBrush"):Brushes.Transparent;
                TextBlock.SetForeground(box,execute.Background);
            }
        }
        refreshToolbar=ThemeLabel;
        ThemeLabel();
        theme.Click+=(_,_)=>ToggleTheme();
        StyleButton(theme);
        theme.SetResourceReference(Button.BackgroundProperty,"ThemeSwitchBrush");
        theme.SetResourceReference(Button.ForegroundProperty,"SurfaceBrush");
        Place(topRow,theme,false);
        header.Children.Add(new ScrollViewer {Content=toolbar, HorizontalContentAlignment=HorizontalAlignment.Stretch,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var strip=new WrapPanel();

        link.ToolTip="При подключении нижний слой учитывает только активные столбцы, при отключении — все.";
        link.Click+=(_,_)=>{connected=!connected;Reset();};

        strip.Children.Add(Label("Темп"));
        var speed=new Slider { Minimum=1, Maximum=10, Value=2, Width=105, VerticalAlignment=VerticalAlignment.Center,
            Style=(Style)FindResource("DensitySlider"),IsSnapToTickEnabled=true, TickFrequency=1 };
        var speedText=Label("2 шага/с");
        timer.Interval=TimeSpan.FromMilliseconds(500);
        speed.ValueChanged+=(_,_)=>{timer.Interval=TimeSpan.FromMilliseconds(1000/speed.Value);speedText.Text=$"{speed.Value:0} шаг/с";};
        strip.Children.Add(speed); strip.Children.Add(speedText);
        void Key(Brush color,string text)
        {
            var item=new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(9,0,0,0) };
            item.Children.Add(new System.Windows.Shapes.Path { Fill=color, Data=Geometry.Parse("M0,4 H19 V0 L28,5.5 19,11 V7 H0 Z"),VerticalAlignment=VerticalAlignment.Center });
            item.Children.Add(Label(text));
            strip.Children.Add(item);
        }
        Key(One,"1"); Key(Zero,"0"); Key(Transition,"A → B"); foreach(var state in new[]{"A","B"})
        {
            var entry=new StackPanel {Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};
            entry.Children.Add(new Border {Width=23,Height=21,CornerRadius=new CornerRadius(7),
                BorderBrush=Brushes.Gray,BorderThickness=new Thickness(1),Background=state=="A"?Brushes.White:Ink,
                Child=new TextBlock {Text=state,Foreground=state=="A"?Ink:Brushes.White,FontWeight=FontWeights.Bold,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});
            entry.Children.Add(Label(state=="A"?"исходное состояние":"элемент вычеркнут"));
            strip.Children.Add(entry);
        }

        header.Children.Add(strip);
        header.Children.Add(caption);
        var top=Card(header);DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var footer=new System.Windows.Controls.Primitives.UniformGrid {Rows=1,Columns=3};
        void Summary(string title,TextBlock value,bool primary=false)
        {
            var group=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
            var label=new TextBlock {Text=title,FontSize=13};
            value.FontSize=17; value.FontWeight=FontWeights.SemiBold;
            value.Margin=new Thickness(0,3,0,0);value.TextWrapping=TextWrapping.Wrap;
            group.Children.Add(label);group.Children.Add(value);
            var card=Card(group);
            card.Padding=new Thickness(16,9,16,9);
            if(primary){card.Background=Ink;label.Foreground=value.Foreground=Brushes.White;}
            else
            {
                card.SetResourceReference(Border.BackgroundProperty,"ComparisonCardBrush");
                foreach(TextBlock item in group.Children) item.SetResourceReference(TextBlock.ForegroundProperty,"InkBrush");
            }
            footer.Children.Add(card);
        }
        Summary("Результат",output,true);
        Summary("С проводом MX → нижний слой",withLink);
        Summary("Без провода MX → нижний слой",withoutLink);
        DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var fit = new Viewbox { Child=board, Stretch=Stretch.Uniform, StretchDirection=StretchDirection.DownOnly };
        var scroll = new ScrollViewer {Content=fit,HorizontalContentAlignment=HorizontalAlignment.Center,
            VerticalContentAlignment=VerticalAlignment.Center,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        void FitBoard() {
            fit.Width=Math.Max(Math.Max(1,scroll.ActualWidth-20), (90+105*(matrix.Columns+1)+136)*.65);
            fit.Height=Math.Max(Math.Max(1,scroll.ActualHeight-20),64*(matrix.Rows+2)*.65);
        }
        scroll.SizeChanged+=(_,_)=>FitBoard();
        board.SizeChanged+=(_,_)=>FitBoard();
        root.Children.Add(Card(scroll));
        Content=shell;
        Reset();
        timer.Tick+=(_,_)=>Next();Closed+=(_,_)=>{timer.Stop(); };
    }

    internal int[] FinalRows {get;private set;}=[];

    private readonly Action refreshToolbar;
    internal void ToggleTheme()
    {
        dark=!dark;
        App.SetTheme(dark);
        refreshToolbar();
        Draw();
    }

    private void LoadText(Func<string> read)
    {
        timer.Stop();
        try {
            var parsed=MatrixTextParser.Parse(read());
            if(!parsed.Success){MessageBox.Show(this,parsed.Error!.Message);return;}
            if(parsed.Matrix!.Rows>9 || parsed.Matrix.Columns>9) {
                MessageBox.Show(this,"Для аппаратной схемы допустимо до 9 строк и 9 столбцов.","Размер матрицы");
                return;
            }
            matrix=parsed.Matrix;Reset();
        } catch(Exception ex){MessageBox.Show(this,ex.Message);}
    }
    private void Reset()
    {
        timer.Stop();
        rowInput.SelectedIndex=matrix.Rows-1;
        columnInput.SelectedIndex=matrix.Columns-1;
        position=0;
        link.Content=connected?"MX → нижний слой   ● ВКЛ":"MX → нижний слой   ○ ВЫКЛ";
        var on=SignalModel.Run(matrix,true);
        var off=SignalModel.Run(matrix,false);
        frames=connected?on:off;
        static string FormatRows(int[] rows)=>rows.Length==0?"Покрытия нет":string.Join(", ",rows.Select(r=>r+1))+$"  ({rows.Length} шт.)";
        withLink.Text=FormatRows(on[^1].Selected);
        withoutLink.Text=FormatRows(off[^1].Selected);
        FinalRows=frames[^1].Selected;
        Draw();
    }
    internal void ShowFirstPulse(bool linkEnabled)
    {
        connected=linkEnabled;
        Reset();
        position=Math.Max(0,frames.FindIndex(f=>f.Cv));
        Draw();
    }

    internal Task ShowFirstOutput()
    {

        position=Math.Max(0,frames.FindLastIndex(f=>f.Row>=0 && f.Mx!=0));
        Draw();
        return Task.CompletedTask;
    }
    private void Next(){if(position+1<frames.Count){position++;Draw();}else timer.Stop();}
    private void Draw()
    {
        var f=frames[position];
        static bool Bit(ulong mask,int i)=>(mask & (1UL<<i))!=0; board.Children.Clear(); board.RowDefinitions.Clear(); board.ColumnDefinitions.Clear();
        for(int r=0;r<matrix.Rows+2;r++) board.RowDefinitions.Add(new RowDefinition { Height=new GridLength(64) });
        for(int c=0;c<matrix.Columns+2;c++) board.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(c==0?90:105) });
        board.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(136)});
        var resultRows=f.Selected;

        void Band(int index,bool vertical,bool focus)
        {
            var color=vertical?Color.FromRgb(57,128,255):Color.FromRgb(0,176,128);
            var band=new Border {IsHitTestVisible=false,CornerRadius=new CornerRadius(12),
                Margin=new Thickness(1),BorderThickness=new Thickness(1),
                Background=new SolidColorBrush(Color.FromArgb((byte)(focus?65:30),color.R,color.G,color.B)),
                BorderBrush=new SolidColorBrush(Color.FromArgb((byte)(focus?185:85),color.R,color.G,color.B))};
            if(vertical){Grid.SetColumn(band,index+1);Grid.SetRowSpan(band,matrix.Rows+2);}
            else {Grid.SetRow(band,index+1);Grid.SetColumnSpan(band,matrix.Columns+2);}
            System.Windows.Controls.Panel.SetZIndex(band,2);
            board.Children.Add(band);
        }
        bool running=position>0 && position<frames.Count-1;
        if(running){
            for(int c=0;c<matrix.Columns;c++){
                bool focus=c==f.ScanX || c==f.Column;
                if(focus || (f.Column<0 && f.ScanX<0 && Bit(f.Mx,c))) Band(c,true,focus);
            }
            for(int r=0;r<matrix.Rows;r++){
                bool focus=r==f.ScanY || r==f.Row;
                if(focus || (f.ScanY<0 && f.Row<0 && Bit(f.My,r))) Band(r,false,focus);
            }
        }
        void Implicant(int r)
        {
            bool selected=resultRows.Contains(r);
            bool hit=f.ScanY==r && Bit(f.Right,r);
            var green=dark?Brushes.MediumSpringGreen:Brushes.DarkGreen;
            var card=new Border {Margin=new Thickness(0,10,3,10),CornerRadius=new CornerRadius(13),
                Background=selected?new SolidColorBrush(Color.FromArgb(60,0,188,123)):Panel,
                BorderBrush=selected?green:hit?Transition:Rim,BorderThickness=new Thickness(selected||hit?2:1),
                Child=new TextBlock {Text=$"{r+1}-я импл."+(selected?"   ✓":hit?"   →":""),
                    FontWeight=FontWeights.SemiBold,FontSize=15,Foreground=selected?green:TextInk,
                    VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center}};
            Grid.SetColumn(card,matrix.Columns+2);Grid.SetRow(card,r+1);board.Children.Add(card);
        }
        void Header(int r,int c,string label,bool? signal=null)
        {
            var card=new Border { Margin=new Thickness(5,7,5,7), CornerRadius=new CornerRadius(15),
                Background=Panel, BorderThickness=new Thickness(signal.HasValue?2:1),
                BorderBrush=signal.HasValue?(signal.Value?One:Zero):Rim,
                Child=new TextBlock { Text=signal.HasValue?$"№ {label}\n{(signal.Value?1:0)}":label, TextAlignment=TextAlignment.Center, FontSize=signal.HasValue?15:14,FontWeight=FontWeights.SemiBold,
                    Foreground=TextInk,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center }};
            Grid.SetRow(card,r);Grid.SetColumn(card,c);System.Windows.Controls.Panel.SetZIndex(card,3);
            board.Children.Add(card);
        }
        var corner=new Grid {Margin=new Thickness(3)};
        corner.Children.Add(new Border { CornerRadius=new CornerRadius(14),Background=Panel,BorderBrush=Rim,BorderThickness=new Thickness(1) });
        corner.Children.Add(new System.Windows.Shapes.Line {X1=9,Y1=6,X2=75,Y2=52,Stroke=Secondary,StrokeThickness=1.4});
        corner.Children.Add(new TextBlock {Text="MX ↓",Foreground=TextInk,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,6,7,0)});
        corner.Children.Add(new TextBlock {Text="MY →",Foreground=TextInk,FontWeight=FontWeights.Bold,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(7,0,0,6)});
        board.Children.Add(corner);
        void FrameCell(int index,bool vertical)
        {
            var scan=vertical?f.ScanY:f.ScanX;
            int chosen=vertical?f.Row:f.Column;
            bool ready=Bit(vertical?f.Right:f.Bottom,index);
            bool current=index==scan, won=index==chosen || current && ready;
            bool reached=index<=(scan>=0?scan:chosen);
            var tile=new Canvas {Width=105, Height=64, ToolTip=$"{(vertical?"Правое":"Нижнее")} обрамление, элемент {index+1}. "+
                (won?"Выход выбран":ready?"Готов к выбору":"Передаёт опрос дальше")};
            void Put(FrameworkElement child,double x,double y)
            {Canvas.SetLeft(child,x);Canvas.SetTop(child,y);tile.Children.Add(child);}
            void Line(double x,double y,double xx,double yy,Brush stroke)
            {tile.Children.Add(new System.Windows.Shapes.Line {X1=x,Y1=y,X2=xx,Y2=yy,Stroke=stroke,StrokeThickness=2});}
            var bus=reached?One:Zero;
            var next=reached&&!ready?One:Zero;
            if(vertical){
                Line(0,43,54,43,Bit(f.Phi[index],matrix.Columns-1)?One:Zero);
                Line(54,0,54,32,bus);Line(54,32,54,64,next);
                Line(54,32,105,32,won?One:Zero);
            }else{
                Line(35,0,35,32,Bit(f.Xi[^1],index)?One:Zero);
                Line(0,32,35,32,bus);Line(35,32,105,32,next);
                Line(35,32,35,60,won?One:Zero);
            }
            double cx=vertical?54:35;
            Put(new Border {Width=32,Height=32,CornerRadius=new CornerRadius(8),
                Background=current?Transition:ready?Ink:Brushes.White,BorderBrush=won?One:Rim,BorderThickness=new Thickness(2),
                Child=new TextBlock {Text=ready?"B":"A",FontSize=15,FontWeight=FontWeights.Bold,
                    Foreground=ready&&!current?Brushes.White:Brushes.Black,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}},cx-16,16);
            Put(new TextBlock {Text=won?(vertical?"→":$"↑ {index+1}"):vertical?"↓":"→",Foreground=won?One:TextInk, FontWeight=FontWeights.Bold,FontSize=14},vertical?73:62,vertical?10:35);
            if(current){
                var move=new TranslateTransform();
                var pulse=new System.Windows.Shapes.Ellipse {Width=9,Height=9,Fill=Transition,Stroke=Brushes.White,StrokeThickness=1.5,RenderTransform=move};
                Put(pulse,-4.5,-4.5);
                void Travel(DependencyProperty prop,double start,double mid,double end){
                    var anim=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames {Duration=timer.Interval};
                    anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(start,TimeSpan.Zero));
                    anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(mid,timer.Interval*.45));
                    anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(end,timer.Interval*.95));
                    move.BeginAnimation(prop,anim);
                }
                Travel(TranslateTransform.XProperty,vertical?54:0,cx,vertical?(ready?99:54):(ready?35:105));
                Travel(TranslateTransform.YProperty,vertical?0:32,32,vertical?(ready?32:64):(ready?60:32));
            }
            Grid.SetRow(tile,vertical?index+1:matrix.Rows+1);
            Grid.SetColumn(tile,vertical?matrix.Columns+1:index+1);board.Children.Add(tile);
        }
        var title=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
        title.Children.Add(new TextBlock {Text="Импликанты",TextAlignment=TextAlignment.Center,FontWeight=FontWeights.SemiBold,FontSize=15,Foreground=TextInk});
        title.Children.Add(new TextBlock {Text="✓  в решении",TextAlignment=TextAlignment.Center,FontSize=12,Foreground=Secondary});
        var heading=new Border {Child=title,CornerRadius=new CornerRadius(15),Margin=new Thickness(3),Background=Panel,BorderBrush=Rim,BorderThickness=new Thickness(1)};
        Grid.SetColumn(heading,matrix.Columns+2);
        board.Children.Add(heading);
        Header(0,matrix.Columns+1,"S₀ ↓");
        Header(matrix.Rows+1,0,"T₀ →");
        for(int c=0;c<matrix.Columns;c++) Header(0,c+1,(c+1).ToString(),Bit(f.Mx,c));
        for(int r=0;r<matrix.Rows;r++) {
            Header(r+1,0,(r+1).ToString(),Bit(f.My,r));
            for(int c=0;c<matrix.Columns;c++)
            {
                var tile = new Canvas { Width=105, Height=64,Background=Brushes.Transparent };
                var plate=new Border { Width=99,Height=58,CornerRadius=new CornerRadius(13),
                    BorderThickness=new Thickness(1),BorderBrush=dark?NightRim:Rim,
                    Background=!dark ? Brushes.White : !Bit(f.Mx,c) ? NightOff : (r==f.Row||c==f.Column) ? NightRim : Night };
                Canvas.SetLeft(plate,3);Canvas.SetTop(plate,3);tile.Children.Add(plate);
                void Wire(double x,double y,double x2,double y2,bool high,string name,bool arrow=true,bool pulse=false)
                {
                    Brush color=pulse?Transition:high?One:Zero;
                    var line=new System.Windows.Shapes.Line {X1=x,Y1=y,X2=x2,Y2=y2,Stroke=color,
                        StrokeThickness=high||pulse?2.1:1.45,ToolTip=$"{name} = {(high?1:0)}"};
                    tile.Children.Add(line);
                    if(!arrow) return;
                    var direction=new Vector(x2-x,y2-y);
                    double length=direction.Length;
                    direction.Normalize();
                    var side=new Vector(-direction.Y,direction.X);
                    var tip=new Point(x,y)+direction*(length*(length==64 ? .76 : length==105 ? .93 : .83));
                    var tail=tip-direction*Math.Min(6,length*.55);
                    tile.Children.Add(new System.Windows.Shapes.Polygon {Fill=color,IsHitTestVisible=false,
                        Points=new PointCollection {tip,tail+side*3,tail-side*3}});
                    if(high && !pulse && length>=26 && matrix.Rows*matrix.Columns<=256)
                    {
                        var dot=new System.Windows.Shapes.Ellipse {Width=4,Height=4,Stroke=One,StrokeThickness=1,Fill=Brushes.White,IsHitTestVisible=false};
                        var move=new TranslateTransform(x-2,y-2);
                        dot.RenderTransform=move;
                        tile.Children.Add(dot);
                        var animation=new System.Windows.Media.Animation.DoubleAnimation(
                            (x==x2?y:y==y2?x:0)-2,(x==x2?y2:x2)-2,TimeSpan.FromMilliseconds(950))
                            {RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever};
                        move.BeginAnimation(x==x2?TranslateTransform.YProperty:TranslateTransform.XProperty,animation);
                    }
                }
                void Tag(bool state,double x,double y,bool changed) {
                    var tag=new Border {Background=changed?Transition:state?Ink:Brushes.White, CornerRadius=new CornerRadius(7), BorderBrush=state?Ink:Low,BorderThickness=new Thickness(1),Width=23,Height=21,
                        Child=new TextBlock {Text=state?"B":"A",HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.Bold,Foreground=state && !changed?Brushes.White:Ink}};
                    Canvas.SetLeft(tag,x);Canvas.SetTop(tag,y);tile.Children.Add(tag);
                }
                var prev=frames[Math.Max(0,position-1)];
                bool up=f.Cv && Bit(f.Upper[r]^prev.Upper[r],c);
                bool down=f.Cn && Bit(f.Lower[r]^prev.Lower[r],c);
                bool mx=Bit(f.Mx,c),my=Bit(f.My,r);
                Wire(35,0,35,10,r>0 && Bit(f.Xi[r-1],c),"Вход сверху");
                Wire(35,29,35,64,Bit(f.Xi[r],c),"Выход ↓",true,up);
                Wire(0,43,50,43,c>0 && Bit(f.Phi[r],c-1),"Вход слева");
                Wire(73,43,105,43,Bit(f.Phi[r],c),"Выход →",true,down);
                Wire(12,0,12,64,mx,"MX ↓");
                Wire(12,18,24,18,mx,"MX → верхний слой");
                Wire(0,58,105,58,my,"MY →");
                Wire(61,58,61,53,my,"MY → Сн",false);
                if(connected)
                    Wire(12,35,50,35,mx,"MX → нижний слой");
                else
                {
                    Wire(12,35,21,35,mx,"Отвод MX",false);
                    Wire(21,35,29,39,mx,"Контакт разомкнут",false);
                }
                Tag(Bit(f.Upper[r],c),24,9,up);
                Tag(Bit(f.Lower[r],c),50,32,down);
                tile.ToolTip=$"Строка {r+1}, столбец {c+1}\nMX ↓ {(mx?1:0)}   MY → {(my?1:0)}\nВыход ↓ {(Bit(f.Xi[r],c)?1:0)}   Выход → {(Bit(f.Phi[r],c)?1:0)}\nMX → нижний слой: {(connected?(mx?"1":"0"):"разомкнут")}";
                var bit=new TextBlock {Text=matrix[r,c]?"1":"0",FontWeight=FontWeights.Bold,FontSize=16,Foreground=matrix[r,c]?TextInk:Secondary};
                Canvas.SetLeft(bit,80);Canvas.SetTop(bit,6);tile.Children.Add(bit);
                int rr=r, cc=c;
                tile.Cursor=System.Windows.Input.Cursors.Hand;
                tile.MouseLeftButtonDown+=(_,_)=>{matrix=matrix.WithCell(rr,cc,!matrix[rr,cc]);Reset();};
                Grid.SetRow(tile,r+1);Grid.SetColumn(tile,c+1);board.Children.Add(tile);
            }
            FrameCell(r,true);
            Implicant(r);
        }
        for(int c=0;c<matrix.Columns;c++) FrameCell(c,false);
        caption.Text=$"{position+1}/{frames.Count}    Св = {(f.Cv?1:0)}    Сн = {(f.Cn?1:0)}     {f.Caption}";
        output.Text=f.Selected.Length==0?"—":string.Join(", ",f.Selected.Select(r=>r+1));
    }
}

