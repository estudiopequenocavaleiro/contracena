using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using MahApps.Metro.IconPacks;

namespace PresentationApp.Views;

public sealed class HelpWindow : Window
{
    private sealed record HelpItem(string Icon, string Title, string Detail, string Accent);
    private static readonly Dictionary<string, (string Subtitle, HelpItem[] Items)> ContentByArea = new()
    {
        ["Ferramentas"] = ("Controle o que o público vê durante a apresentação.", new[]
        {
            new HelpItem("Snowflake", "Congelar", "Pausa o quadro transmitido. Clique novamente para voltar ao vivo.", "#60A5FA"),
            new HelpItem("EyeOff", "Ocultar", "Substitui a transmissão por uma tela preta, mantendo a sessão aberta.", "#F87171"),
            new HelpItem("Lightbulb", "Spotlight", "Role sobre o preview para ampliar. Arraste com o botão do meio para deslocar o foco.", "#FBBF24"),
            new HelpItem("Pencil", "Anotações", "Desenhe no preview. Escolha forma, cor, espessura e duração da tinta.", "#A78BFA"),
            new HelpItem("Clock", "Tempo da tinta", "Escolha 3, 5 ou 10 segundos para a tinta esmaecer; o alfinete a mantém até limpar a tela.", "#C084FC"),
            new HelpItem("MousePointer", "Cursor", "Destaca o mouse real. Shift + rolagem no preview ajusta seu tamanho.", "#34D399"),
            new HelpItem("Star", "Qualidade de captura", "Reduza a qualidade se precisar melhorar o FPS; mais estrelas preservam mais detalhes.", "#FBBF24"),
            new HelpItem("Eraser", "Limpar", "Remove as anotações existentes do quadro.", "#FB923C")
        }),
        ["Cenas"] = ("Prepare fontes e troque o conteúdo apresentado.", new[]
        {
            new HelpItem("Plus", "Criar cena", "Adiciona uma cena vazia para organizar outro momento da aula.", "#A78BFA"),
            new HelpItem("Monitor", "Adicionar fonte", "Inclui uma janela, um monitor escolhido ou uma imagem na cena selecionada.", "#60A5FA"),
            new HelpItem("Trash2", "Excluir cena", "Remove a cena selecionada. A última cena é preservada.", "#F87171"),
            new HelpItem("Layers", "Reorganizar", "Arraste uma cena pelo cartão e solte na posição indicada.", "#34D399"),
            new HelpItem("Clapperboard", "Transição", "Escolha corte, fade, zoom ou slide. O efeito aparece na transmissão.", "#FB923C"),
            new HelpItem("Clock", "Velocidade", "Define quanto tempo dura a transição entre duas cenas.", "#FBBF24")
        }),
        ["Preview"] = ("Seu espaço para preparar e acompanhar a apresentação.", new[]
        {
            new HelpItem("Eye", "Acompanhar", "Veja a cena selecionada e as ferramentas em tempo real.", "#60A5FA"),
            new HelpItem("Move", "Mover fonte", "Clique na fonte e arraste. Clique fora para desmarcar.", "#A78BFA"),
            new HelpItem("Maximize", "Redimensionar", "Arraste as alças da fonte selecionada para ajustar sua posição e tamanho.", "#34D399"),
            new HelpItem("Search", "Foco ampliado", "Com o spotlight ativo, use o atalho configurado para preencher o preview com a área focalizada.", "#FBBF24"),
            new HelpItem("Pen", "Desenhar", "As anotações feitas aqui são posicionadas na transmissão.", "#EC4899")
        })
    };

    public HelpWindow(string area, Window owner)
    {
        var data = ContentByArea[area];
        if (owner.IsLoaded) Owner = owner;
        Title = "Ajuda · " + area;
        Width = 680;
        Height = Math.Min(760, Math.Max(500, owner.ActualHeight - 24));
        MinWidth = 480;
        WindowStartupLocation = owner.IsLoaded ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
        Topmost = owner.Topmost;
        ResizeMode = ResizeMode.CanResize;
        SetResourceReference(BackgroundProperty, "BgBaseBrush");
        Icon = owner.Icon;
        var outer = new Grid { Margin = new Thickness(22) };
        outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var banner = new Border
        {
            CornerRadius = new CornerRadius(14), Padding = new Thickness(22, 20, 22, 22),
            Margin = new Thickness(0, 0, 0, 18), ClipToBounds = true,
            Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromRgb(26, 27, 49), 0),
                    new(Color.FromRgb(23, 26, 45), .65),
                    new(Color.FromRgb(48, 29, 82), 1)
                }, new Point(0, 0), new Point(1, 1))
        };
        var bannerGrid = new Grid();
        var wave = new Path
        {
            Data = Geometry.Parse("M 0,55 C 100,4 160,97 265,44 S 440,28 600,-15"),
            Stroke = new SolidColorBrush(Color.FromArgb(85, 167, 139, 250)),
            StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Width = 180, Height = 50,
            Stretch = Stretch.Fill, IsHitTestVisible = false
        };
        bannerGrid.Children.Add(wave);
        var header = new StackPanel();
        var eyebrow = new TextBlock { Text = "CONTRACENA  /  GUIA RÁPIDO", FontSize = 12, FontWeight = FontWeights.SemiBold };
        eyebrow.SetResourceReference(TextBlock.ForegroundProperty, "AccentPurpleBrush");
        header.Children.Add(eyebrow);
        var title = new TextBlock { Text = area, FontSize = 34, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 4), Foreground = Brushes.White };
        header.Children.Add(title);
        var subtitle = new TextBlock { Text = data.Subtitle, FontSize = 15, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(208, 206, 231)) };
        header.Children.Add(subtitle);
        bannerGrid.Children.Add(header); banner.Child = bannerGrid;
        outer.Children.Add(banner);
        var cards = new StackPanel();
        foreach (var item in data.Items) cards.Children.Add(CreateCard(item));
        var scroll = new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        scroll.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Application.Current.FindResource("GuideScrollBarStyle"));
        Grid.SetRow(scroll, 1); outer.Children.Add(scroll);
        Content = outer;
        Loaded += (_, _) =>
        {
            outer.RenderTransformOrigin = new Point(.5, .1);
            outer.RenderTransform = new ScaleTransform(.96, .96);
            outer.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.96, 1, TimeSpan.FromMilliseconds(180)));
            outer.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.96, 1, TimeSpan.FromMilliseconds(180)));
        };
    }

    private static Border CreateCard(HelpItem item)
    {
        var accent = (Color)ColorConverter.ConvertFromString(item.Accent);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var iconBox = new Border { Width = 54, Height = 54, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(accent), VerticalAlignment = VerticalAlignment.Center };
        var icon = new PackIconLucide { Kind = Enum.Parse<PackIconLucideKind>(item.Icon), Width = 30, Height = 30, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        iconBox.Child = icon; grid.Children.Add(iconBox);
        var copy = new StackPanel(); Grid.SetColumn(copy, 1);
        var title = new TextBlock { Text = item.Title, FontWeight = FontWeights.SemiBold, FontSize = 18, Margin = new Thickness(0, 0, 0, 5) };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush"); copy.Children.Add(title);
        var detail = new TextBlock { Text = item.Detail, TextWrapping = TextWrapping.Wrap, FontSize = 13.5, LineHeight = 20 };
        detail.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush"); copy.Children.Add(detail);
        grid.Children.Add(copy);
        var card = new Border { Child = grid, Padding = new Thickness(17), Margin = new Thickness(0, 0, 10, 12), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), MinHeight = 88 };
        card.SetResourceReference(BackgroundProperty, "SurfaceRaisedBrush"); card.SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");
        return card;
    }
}
