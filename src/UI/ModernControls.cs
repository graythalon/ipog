using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace PodFlow.UI
{
    public static class ModernControls
    {
        // Crisp 24x24 Material/Fluent Vector Geometries
        public const string GeomMusic = "M12,3V13.55C11.41,13.21 10.73,13 10,13C7.79,13 6,14.79 6,17C6,19.21 7.79,21 10,21C12.21,21 14,19.21 14,17V7H18V3H12Z";
        public const string GeomVideo = "M18,4L20,8H17L15,4H13L15,8H12L10,4H8L10,8H7L5,4H4A2,2 0 0,0 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V4H18Z";
        public const string GeomFolder = "M10,4H4C2.89,4 2,4.89 2,6V18A2,2 0 0,0 4,20H20A2,2 0 0,0 22,18V8C22,6.89 21.1,6 20,6H12L10,4Z";
        public const string GeomBolt = "M11,21H10L11,14H7.5C7.1,14 6.7,13.5 7,13.1L13,3H14L13,10H16.5C16.9,10 17.3,10.5 17,10.9L11,21Z";
        public const string GeomTools = "M22.7,19L13.6,9.9C14.5,7.6 14,4.9 12.1,3C10.1,1 7.1,0.6 4.7,1.7L9,6L6,9L1.6,4.7C0.4,7.1 0.9,10.1 2.9,12.1C4.8,14 7.5,14.5 9.8,13.6L18.9,22.7C19.3,23.1 19.9,23.1 20.3,22.7L22.6,20.4C23.1,20 23.1,19.3 22.7,19Z";
        public const string GeomPlay = "M8,5.14V19.14L19,12.14L8,5.14Z";
        public const string GeomPause = "M14,19H18V5H14M6,19H10V5H6V19Z";
        public const string GeomStop = "M6,6H18V18H6V6Z";
        public const string GeomPrev = "M6,18V6H8V18H6M9.5,12L18,6V18L9.5,12Z";
        public const string GeomNext = "M16,18H18V6H16M6,18L14.5,12L6,6V18Z";
        public const string GeomPlus = "M19,13H13V19H11V13H5V11H11V5H13V11H19V13Z";
        public const string GeomDownload = "M5,20H19V18H5M19,9H15V3H9V9H5L12,16L19,9Z";
        public const string GeomTrash = "M19,4H15.5L14.5,3H9.5L8.5,4H5V6H19M6,19A2,2 0 0,0 8,21H16A2,2 0 0,0 18,19V7H6V19Z";
        public const string GeomEdit = "M20.71,7.04C21.1,6.65 21.1,6 20.71,5.63L18.37,3.29C18,2.9 17.35,2.9 16.96,3.29L15.12,5.12L18.87,8.87M3,17.25V21H6.75L17.81,9.93L14.06,6.18L3,17.25Z";
        public const string GeomSearch = "M9.5,3A6.5,6.5 0 0,1 16,9.5C16,11.11 15.41,12.59 14.44,13.73L14.71,14H15.5L20.5,19L19,20.5L14,15.5V14.71L13.73,14.44C12.59,15.41 11.11,16 9.5,16A6.5,6.5 0 0,1 3,9.5A6.5,6.5 0 0,1 9.5,3M9.5,5C7,5 5,7 5,9.5C5,12 7,14 9.5,14C12,14 14,12 14,9.5C14,7 12,5 9.5,5Z";
        public const string GeomRefresh = "M17.65,6.35C16.2,4.9 14.21,4 12,4A8,8 0 0,0 4,12A8,8 0 0,0 12,20C15.73,20 18.84,17.45 19.73,14H17.65C16.83,16.33 14.61,18 12,18A6,6 0 0,1 6,12A6,6 0 0,1 12,6C13.66,6 15.14,6.69 16.22,7.78L13,11H20V4L17.65,6.35Z";
        public const string GeomEject = "M5,17H19V19H5V17M12,5L5.33,15H18.67L12,5Z";
        public const string GeomVolume = "M14,3.23V5.29C16.89,6.15 19,8.83 19,12C19,15.17 16.89,17.84 14,18.7V20.77C18,19.86 21,16.28 21,12C21,7.72 18,4.14 14,3.23M16.5,12C16.5,10.23 15.5,8.71 14,7.97V16C15.5,15.29 16.5,13.76 16.5,12M3,9V15H7L12,20V4L7,9H3Z";
        public const string GeomChevronDown = "M7.41,8.58L12,13.17L16.59,8.58L18,10L12,16L6,10L7.41,8.58Z";
        public const string GeomCheck = "M21,7L9,19L3.5,13.5L4.91,12.09L9,16.17L19.59,5.59L21,7Z";
        public const string GeomIpod = "M7,2H17A2,2 0 0,1 19,4V20A2,2 0 0,1 17,22H7A2,2 0 0,1 5,20V4A2,2 0 0,1 7,2M7,4V11H17V4H7M12,13A3.5,3.5 0 0,0 8.5,16.5A3.5,3.5 0 0,0 12,20A3.5,3.5 0 0,0 15.5,16.5A3.5,3.5 0 0,0 12,13M12,15A1.5,1.5 0 0,1 13.5,16.5A1.5,1.5 0 0,1 12,18A1.5,1.5 0 0,1 10.5,16.5A1.5,1.5 0 0,1 12,15Z";
        public const string GeomSun = "M12,7A5,5 0 0,1 17,12A5,5 0 0,1 12,17A5,5 0 0,1 7,12A5,5 0 0,1 12,7M12,9A3,3 0 0,0 9,12A3,3 0 0,0 12,15A3,3 0 0,0 15,12A3,3 0 0,0 12,9M12,2L14.39,5.42C13.65,5.15 12.84,5 12,5C11.16,5 10.35,5.15 9.61,5.42L12,2M3.34,7L7.5,6.65C6.9,7.16 6.36,7.78 5.94,8.5C5.5,9.24 5.25,10 5.11,10.79L3.34,7M3.36,17L5.12,13.23C5.26,14 5.53,14.78 5.95,15.5C6.37,16.24 6.91,16.86 7.5,17.37L3.36,17M20.65,7L18.88,10.77C18.74,10 18.47,9.23 18.05,8.5C17.63,7.78 17.1,7.15 16.5,6.64L20.65,7M20.64,17L16.5,17.36C17.09,16.85 17.62,16.22 18.04,15.5C18.46,14.77 18.73,14 18.87,13.21L20.64,17M12,22L9.59,18.56C10.33,18.83 11.14,19 12,19C12.82,19 13.63,18.83 14.37,18.56L12,22Z";
        public const string GeomMoon = "M17.75,4.09L15.22,6.03L16.13,9.09L13.5,7.28L10.87,9.09L11.78,6.03L9.25,4.09L12.44,4L13.5,1L14.56,4L17.75,4.09M21.25,11L19.61,12.25L20.2,14.23L18.5,13.06L16.8,14.23L17.39,12.25L15.75,11L17.81,10.95L18.5,9L19.19,10.95L21.25,11M18.97,15.95C19.8,15.87 20.69,17.05 20.16,17.8C19.84,18.25 19.5,18.67 19.08,19.07C15.17,23 8.84,23 4.94,19.07C1.03,15.17 1.03,8.83 4.94,4.93C5.34,4.53 5.76,4.17 6.21,3.85C6.96,3.32 8.14,4.21 8.06,5.04C7.79,7.9 8.75,10.87 10.95,13.06C13.14,15.26 16.1,16.22 18.97,15.95Z";
        public const string GeomShield = "M12,1L3,5V11C3,16.55 6.84,21.74 12,23C17.16,21.74 21,16.55 21,11V5L12,1M10,17L6,13L7.41,11.59L10,14.17L16.59,7.58L18,9L10,17Z";
        public const string GeomClose = "M19,6.41L17.59,5L12,10.59L6.41,5L5,6.41L10.59,12L5,17.59L6.41,19L12,13.41L17.59,19L19,17.59L13.41,12L19,6.41Z";
        public const string GeomImage = "M8.5,13.5L11,16.5L14.5,12L19,18H5M21,19V5C21,3.89 20.1,3 19,3H5A2,2 0 0,0 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19Z";
        public const string GeomSparkles = "M19,1L17.74,3.75L15,5L17.74,6.26L19,9L20.25,6.26L23,5L20.25,3.75M9,4L6.5,9.5L1,12L6.5,14.5L9,20L11.5,14.5L17,12L11.5,9.5M19,15L17.74,17.74L15,19L17.74,20.25L19,23L20.25,20.25L23,19L20.25,17.74";

        public static BitmapImage LoadAppIconImage(string appRootDir)
        {
            try
            {
                // 1. Try embedded assembly resource first
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("podflow.png"))
                {
                    if (s != null)
                    {
                        BitmapImage img = new BitmapImage();
                        img.BeginInit();
                        img.CacheOption = BitmapCacheOption.OnLoad;
                        img.StreamSource = s;
                        img.EndInit();
                        img.Freeze();
                        return img;
                    }
                }

                // 2. Fallback to file next to executable
                string filePath = System.IO.Path.Combine(appRootDir, "assets", "podflow.png");
                if (File.Exists(filePath))
                {
                    BitmapImage img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.UriSource = new Uri(filePath, UriKind.Absolute);
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch { }
            return null;
        }

        public static Path CreateVectorIcon(string geometryData, double size = 14, Brush fillBrush = null, string themeBrushProperty = null)
        {
            Path path = new Path
            {
                Data = Geometry.Parse(geometryData),
                Stretch = Stretch.Uniform,
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                SnapsToDevicePixels = true
            };

            if (!string.IsNullOrEmpty(themeBrushProperty))
                path.SetBinding(Shape.FillProperty, new Binding(themeBrushProperty) { Source = ThemeManager.Instance });
            else if (fillBrush != null)
                path.Fill = fillBrush;
            else
                path.SetBinding(Shape.FillProperty, new Binding("TextMain") { Source = ThemeManager.Instance });

            return path;
        }

        /// <summary>
        /// Installs sleek minimalist pill scrollbars globally on the window so zero chunky Windows 95 scrollbars appear.
        /// </summary>
        public static void ApplyModernScrollBarStyle(FrameworkElement root)
        {
            ThemeManager tm = ThemeManager.Instance;
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>" +
                "  <Grid Background='Transparent'>" +
                "    <Track Name='PART_Track' IsDirectionReversed='True'>" +
                "      <Track.Thumb>" +
                "        <Thumb Cursor='Hand'>" +
                "          <Thumb.Template>" +
                "            <ControlTemplate TargetType='Thumb'>" +
                "              <Border CornerRadius='3' Margin='2,2,2,2' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=ScrollBar}}' Opacity='0.65'/>" +
                "            </ControlTemplate>" +
                "          </Thumb.Template>" +
                "        </Thumb>" +
                "      </Track.Thumb>" +
                "    </Track>" +
                "  </Grid>" +
                "</ControlTemplate>";

            ControlTemplate sbTpl = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);

            Style sbStyle = new Style(typeof(ScrollBar));
            sbStyle.Setters.Add(new Setter(ScrollBar.WidthProperty, 10.0));
            sbStyle.Setters.Add(new Setter(ScrollBar.MinWidthProperty, 10.0));
            sbStyle.Setters.Add(new Setter(ScrollBar.BackgroundProperty, Brushes.Transparent));
            sbStyle.Setters.Add(new Setter(ScrollBar.ForegroundProperty, new Binding("ScrollThumbBrush") { Source = tm }));
            sbStyle.Setters.Add(new Setter(ScrollBar.TemplateProperty, sbTpl));

            root.Resources[typeof(ScrollBar)] = sbStyle;
        }

        /// <summary>
        /// Custom Fluent Slider (accent-filled progress track + crisp circular thumb).
        /// </summary>
        public static Slider CreateModernSlider(double min, double max, double val)
        {
            ThemeManager tm = ThemeManager.Instance;
            Slider s = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = val,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                IsMoveToPointEnabled = true
            };
            s.SetBinding(Slider.ForegroundProperty, new Binding("AccentBrush") { Source = tm });
            s.SetBinding(Slider.BackgroundProperty, new Binding("BorderBrush") { Source = tm });

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Slider'>" +
                "  <Grid VerticalAlignment='Center' Height='16'>" +
                "    <Track Name='PART_Track'>" +
                "      <Track.DecreaseRepeatButton>" +
                "        <RepeatButton Command='Slider.DecreaseLarge'>" +
                "          <RepeatButton.Template>" +
                "            <ControlTemplate TargetType='RepeatButton'>" +
                "              <Border Height='4' CornerRadius='2' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/>" +
                "            </ControlTemplate>" +
                "          </RepeatButton.Template>" +
                "        </RepeatButton>" +
                "      </Track.DecreaseRepeatButton>" +
                "      <Track.IncreaseRepeatButton>" +
                "        <RepeatButton Command='Slider.IncreaseLarge'>" +
                "          <RepeatButton.Template>" +
                "            <ControlTemplate TargetType='RepeatButton'>" +
                "              <Border Height='4' CornerRadius='2' Background='{Binding Background, RelativeSource={RelativeSource AncestorType=Slider}}'/>" +
                "            </ControlTemplate>" +
                "          </RepeatButton.Template>" +
                "        </RepeatButton>" +
                "      </Track.IncreaseRepeatButton>" +
                "      <Track.Thumb>" +
                "        <Thumb Cursor='Hand'>" +
                "          <Thumb.Template>" +
                "            <ControlTemplate TargetType='Thumb'>" +
                "              <Ellipse Width='12' Height='12' Fill='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}' Stroke='White' StrokeThickness='1.5'/>" +
                "            </ControlTemplate>" +
                "          </Thumb.Template>" +
                "        </Thumb>" +
                "      </Track.Thumb>" +
                "    </Track>" +
                "  </Grid>" +
                "</ControlTemplate>";

            s.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
            return s;
        }

        public static ListBox CreateVirtualizedTableListBox()
        {
            ThemeManager tm = ThemeManager.Instance;
            ListBox lb = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };

            VirtualizingStackPanel.SetIsVirtualizing(lb, true);
            VirtualizingStackPanel.SetVirtualizationMode(lb, VirtualizationMode.Recycling);
            ScrollViewer.SetHorizontalScrollBarVisibility(lb, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(lb, ScrollBarVisibility.Auto);
            ScrollViewer.SetCanContentScroll(lb, true);

            // Clean row container style with zero default blue Aero border
            Style itemStyle = new Style(typeof(ListBoxItem));
            itemStyle.Setters.Add(new Setter(ListBoxItem.PaddingProperty, new Thickness(0)));
            itemStyle.Setters.Add(new Setter(ListBoxItem.MarginProperty, new Thickness(0)));
            itemStyle.Setters.Add(new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            itemStyle.Setters.Add(new Setter(ListBoxItem.BackgroundProperty, Brushes.Transparent));
            itemStyle.Setters.Add(new Setter(ListBoxItem.FocusVisualStyleProperty, null));

            ControlTemplate itemTpl = new ControlTemplate(typeof(ListBoxItem));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "RowBd");
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            bd.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            bd.AppendChild(cp);
            itemTpl.VisualTree = bd;

            Trigger hoverTrig = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrig.Setters.Add(new Setter(Border.BackgroundProperty, new Binding("SurfaceHover") { Source = tm }, "RowBd"));
            itemTpl.Triggers.Add(hoverTrig);

            Trigger selTrig = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            selTrig.Setters.Add(new Setter(Border.BackgroundProperty, new Binding("AccentSoftBrush") { Source = tm }, "RowBd"));
            itemTpl.Triggers.Add(selTrig);

            itemStyle.Setters.Add(new Setter(ListBoxItem.TemplateProperty, itemTpl));
            lb.ItemContainerStyle = itemStyle;

            return lb;
        }

        public static Border CreateCard(UIElement content, int padding = 18, int cornerRadius = 10)
        {
            ThemeManager tm = ThemeManager.Instance;
            Border border = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(cornerRadius),
                Padding = new Thickness(padding),
                Child = content
            };
            border.SetBinding(Border.BackgroundProperty, new Binding("SurfaceBackground") { Source = tm });
            border.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });
            border.SetBinding(TextElement.ForegroundProperty, new Binding("TextMain") { Source = tm });
            return border;
        }

        public static Button CreatePrimaryButton(string text, RoutedEventHandler onClick = null, string iconGeom = null)
        {
            ThemeManager tm = ThemeManager.Instance;
            StackPanel contentStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!string.IsNullOrEmpty(iconGeom))
            {
                Path icon = CreateVectorIcon(iconGeom, 13, Brushes.White);
                icon.Margin = new Thickness(0, 0, 6, 0);
                contentStack.Children.Add(icon);
            }
            contentStack.Children.Add(new TextBlock
            {
                Text = text,
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });

            Button btn = new Button
            {
                Content = contentStack,
                Foreground = Brushes.White,
                Padding = new Thickness(14, 7, 14, 7),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btn.SetBinding(Button.BackgroundProperty, new Binding("AccentBrush") { Source = tm });

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            borderFactory.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(presenter);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.MouseEnter += (s, e) => btn.SetBinding(Button.BackgroundProperty, new Binding("AccentDarkBrush") { Source = tm });
            btn.MouseLeave += (s, e) => btn.SetBinding(Button.BackgroundProperty, new Binding("AccentBrush") { Source = tm });

            if (onClick != null) btn.Click += onClick;
            return btn;
        }

        public static Button CreateSecondaryButton(string text, RoutedEventHandler onClick = null, string iconGeom = null)
        {
            ThemeManager tm = ThemeManager.Instance;
            StackPanel contentStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!string.IsNullOrEmpty(iconGeom))
            {
                Path icon = CreateVectorIcon(iconGeom, 13, null, "TextSecondary");
                icon.Margin = new Thickness(0, 0, 6, 0);
                contentStack.Children.Add(icon);
            }
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            tb.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMain") { Source = tm });
            contentStack.Children.Add(tb);

            Button btn = new Button
            {
                Content = contentStack,
                Padding = new Thickness(12, 7, 12, 7),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            btn.SetBinding(Button.BackgroundProperty, new Binding("SurfaceElevated") { Source = tm });
            btn.SetBinding(Button.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            borderFactory.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderThicknessProperty, new Binding("BorderThickness") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(presenter);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.MouseEnter += (s, e) => btn.SetBinding(Button.BackgroundProperty, new Binding("SurfaceHover") { Source = tm });
            btn.MouseLeave += (s, e) => btn.SetBinding(Button.BackgroundProperty, new Binding("SurfaceElevated") { Source = tm });

            if (onClick != null) btn.Click += onClick;
            return btn;
        }

        public static Button CreateIconButton(string geom, string tooltip, RoutedEventHandler onClick, bool isAccent = false, bool isDanger = false, double size = 30)
        {
            ThemeManager tm = ThemeManager.Instance;
            Path icon;
            if (isAccent) icon = CreateVectorIcon(geom, 13, Brushes.White);
            else if (isDanger) icon = CreateVectorIcon(geom, 13, null, "TextMuted");
            else icon = CreateVectorIcon(geom, 13, null, "TextSecondary");

            Button btn = new Button
            {
                Content = icon,
                Width = size,
                Height = size,
                ToolTip = tooltip,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(isAccent ? 0 : 1)
            };

            if (isAccent)
            {
                btn.SetBinding(Button.BackgroundProperty, new Binding("AccentBrush") { Source = tm });
            }
            else
            {
                btn.Background = Brushes.Transparent;
                btn.BorderThickness = new Thickness(0);
            }

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            border.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            template.VisualTree = border;
            btn.Template = template;

            btn.MouseEnter += (s, e) =>
            {
                if (isAccent) btn.SetBinding(Button.BackgroundProperty, new Binding("AccentDarkBrush") { Source = tm });
                else if (isDanger)
                {
                    btn.SetBinding(Button.BackgroundProperty, new Binding("DangerBrush") { Source = tm });
                    icon.Fill = Brushes.White;
                }
                else
                {
                    btn.SetBinding(Button.BackgroundProperty, new Binding("SurfaceHover") { Source = tm });
                    icon.SetBinding(Shape.FillProperty, new Binding("TextMain") { Source = tm });
                }
            };
            btn.MouseLeave += (s, e) =>
            {
                if (isAccent) btn.SetBinding(Button.BackgroundProperty, new Binding("AccentBrush") { Source = tm });
                else
                {
                    btn.Background = Brushes.Transparent;
                    icon.SetBinding(Shape.FillProperty, new Binding(isDanger ? "TextMuted" : "TextSecondary") { Source = tm });
                }
            };

            if (onClick != null) btn.Click += onClick;
            return btn;
        }

        public static Border CreateModernSearchBox(string placeholder, out TextBox textBoxOut, double width = 260)
        {
            ThemeManager tm = ThemeManager.Instance;
            Border wrapper = new Border
            {
                Width = width,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 10, 0)
            };
            wrapper.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = tm });
            wrapper.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Path searchIcon = CreateVectorIcon(GeomSearch, 13, null, "TextMuted");
            searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(searchIcon, 0);
            grid.Children.Add(searchIcon);

            TextBlock watermark = new TextBlock
            {
                Text = placeholder,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            watermark.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = tm });
            Grid.SetColumn(watermark, 1);
            grid.Children.Add(watermark);

            TextBox tb = CreateBareThemedTextBox();
            TextBlock wmRef = watermark;
            tb.TextChanged += (s, e) =>
            {
                wmRef.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            tb.GotFocus += (s, e) => wrapper.SetBinding(Border.BorderBrushProperty, new Binding("AccentBrush") { Source = tm });
            tb.LostFocus += (s, e) => wrapper.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            Grid.SetColumn(tb, 1);
            grid.Children.Add(tb);

            wrapper.Child = grid;
            textBoxOut = tb;
            return wrapper;
        }

        public static Border CreateModernTextBox(string placeholder, out TextBox textBoxOut, string initialValue = "")
        {
            ThemeManager tm = ThemeManager.Instance;
            Border wrapper = new Border
            {
                Height = 34,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 10, 0)
            };
            wrapper.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = tm });
            wrapper.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            Grid grid = new Grid();
            TextBlock watermark = new TextBlock
            {
                Text = placeholder,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Visibility = string.IsNullOrEmpty(initialValue) ? Visibility.Visible : Visibility.Collapsed
            };
            watermark.SetBinding(TextBlock.ForegroundProperty, new Binding("TextMuted") { Source = tm });
            grid.Children.Add(watermark);

            TextBox tb = CreateBareThemedTextBox();
            tb.Text = initialValue ?? "";
            TextBlock wmRef = watermark;
            tb.TextChanged += (s, e) =>
            {
                wmRef.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            tb.GotFocus += (s, e) => wrapper.SetBinding(Border.BorderBrushProperty, new Binding("AccentBrush") { Source = tm });
            tb.LostFocus += (s, e) => wrapper.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            grid.Children.Add(tb);
            wrapper.Child = grid;
            textBoxOut = tb;
            return wrapper;
        }

        private static TextBox CreateBareThemedTextBox()
        {
            ThemeManager tm = ThemeManager.Instance;
            TextBox tb = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            tb.SetBinding(TextBox.ForegroundProperty, new Binding("TextMain") { Source = tm });
            tb.SetBinding(TextBox.CaretBrushProperty, new Binding("AccentBrush") { Source = tm });

            ControlTemplate template = new ControlTemplate(typeof(TextBox));
            FrameworkElementFactory scrollViewer = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
            scrollViewer.SetValue(ScrollViewer.VerticalAlignmentProperty, VerticalAlignment.Center);
            template.VisualTree = scrollViewer;
            tb.Template = template;

            return tb;
        }

        public static ComboBox CreateModernComboBox(double height = 34)
        {
            ThemeManager tm = ThemeManager.Instance;
            ComboBox cb = new ComboBox
            {
                Height = height,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Cursor = Cursors.Hand,
                SnapsToDevicePixels = true
            };
            cb.SetBinding(ComboBox.ForegroundProperty, new Binding("TextMain") { Source = tm });
            cb.SetBinding(ComboBox.BackgroundProperty, new Binding("InputBackground") { Source = tm });
            cb.SetBinding(ComboBox.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            Style itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, new Binding("TextMain") { Source = tm }));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, new Binding("SurfaceElevated") { Source = tm }));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.PaddingProperty, new Thickness(10, 7, 10, 7)));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.CursorProperty, Cursors.Hand));

            ControlTemplate itemTemplate = new ControlTemplate(typeof(ComboBoxItem));
            FrameworkElementFactory itemBorder = new FrameworkElementFactory(typeof(Border), "ItemBd");
            itemBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            itemBorder.SetValue(Border.MarginProperty, new Thickness(4, 2, 4, 2));
            itemBorder.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            itemBorder.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });

            FrameworkElementFactory itemCp = new FrameworkElementFactory(typeof(ContentPresenter));
            itemCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            itemBorder.AppendChild(itemCp);
            itemTemplate.VisualTree = itemBorder;

            Trigger hoverTrig = new Trigger { Property = ComboBoxItem.IsHighlightedProperty, Value = true };
            hoverTrig.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, new Binding("AccentBrush") { Source = tm }));
            hoverTrig.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, Brushes.White));
            itemTemplate.Triggers.Add(hoverTrig);

            itemStyle.Setters.Add(new Setter(ComboBoxItem.TemplateProperty, itemTemplate));
            cb.ItemContainerStyle = itemStyle;

            ControlTemplate cbTemplate = new ControlTemplate(typeof(ComboBox));
            FrameworkElementFactory rootGrid = new FrameworkElementFactory(typeof(Grid));

            ControlTemplate toggleTemplate = new ControlTemplate(typeof(ToggleButton));
            FrameworkElementFactory tbBorder = new FrameworkElementFactory(typeof(Border));
            tbBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            tbBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            tbBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = tm });
            tbBorder.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            FrameworkElementFactory arrowPath = new FrameworkElementFactory(typeof(Path));
            arrowPath.SetValue(Path.DataProperty, Geometry.Parse(GeomChevronDown));
            arrowPath.SetValue(Path.WidthProperty, 11.0);
            arrowPath.SetValue(Path.HeightProperty, 11.0);
            arrowPath.SetValue(Path.StretchProperty, Stretch.Uniform);
            arrowPath.SetValue(Path.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            arrowPath.SetValue(Path.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrowPath.SetValue(Path.MarginProperty, new Thickness(0, 0, 9, 0));
            arrowPath.SetBinding(Path.FillProperty, new Binding("TextMuted") { Source = tm });
            tbBorder.AppendChild(arrowPath);
            toggleTemplate.VisualTree = tbBorder;

            FrameworkElementFactory toggleBtn = new FrameworkElementFactory(typeof(ToggleButton), "ToggleButton");
            toggleBtn.SetValue(ToggleButton.TemplateProperty, toggleTemplate);
            toggleBtn.SetValue(ToggleButton.FocusableProperty, false);
            toggleBtn.SetValue(ToggleButton.ClickModeProperty, ClickMode.Press);
            toggleBtn.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsDropDownOpen")
            {
                Mode = BindingMode.TwoWay,
                RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
            });
            rootGrid.AppendChild(toggleBtn);

            FrameworkElementFactory contentSite = new FrameworkElementFactory(typeof(ContentPresenter), "ContentSite");
            contentSite.SetValue(ContentPresenter.IsHitTestVisibleProperty, false);
            contentSite.SetBinding(ContentPresenter.ContentProperty, new Binding("SelectionBoxItem") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            contentSite.SetBinding(ContentPresenter.ContentTemplateProperty, new Binding("SelectionBoxItemTemplate") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            contentSite.SetValue(ContentPresenter.MarginProperty, new Thickness(10, 0, 26, 0));
            contentSite.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            contentSite.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            contentSite.SetBinding(TextElement.ForegroundProperty, new Binding("TextMain") { Source = tm });
            rootGrid.AppendChild(contentSite);

            FrameworkElementFactory popup = new FrameworkElementFactory(typeof(Popup), "Popup");
            popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
            popup.SetBinding(Popup.IsOpenProperty, new Binding("IsDropDownOpen") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            popup.SetValue(Popup.AllowsTransparencyProperty, true);
            popup.SetValue(Popup.FocusableProperty, false);
            popup.SetValue(Popup.PopupAnimationProperty, PopupAnimation.Fade);

            FrameworkElementFactory dropDownBorder = new FrameworkElementFactory(typeof(Border), "DropDownBorder");
            dropDownBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            dropDownBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            dropDownBorder.SetValue(Border.MarginProperty, new Thickness(0, 4, 0, 0));
            dropDownBorder.SetValue(Border.PaddingProperty, new Thickness(2, 4, 2, 4));
            dropDownBorder.SetBinding(Border.MinWidthProperty, new Binding("ActualWidth") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            dropDownBorder.SetValue(Border.MaxHeightProperty, 240.0);
            dropDownBorder.SetBinding(Border.BackgroundProperty, new Binding("SurfaceElevated") { Source = tm });
            dropDownBorder.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            FrameworkElementFactory scrollViewer = new FrameworkElementFactory(typeof(ScrollViewer));
            scrollViewer.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
            FrameworkElementFactory itemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            scrollViewer.AppendChild(itemsPresenter);
            dropDownBorder.AppendChild(scrollViewer);
            popup.AppendChild(dropDownBorder);
            rootGrid.AppendChild(popup);

            cbTemplate.VisualTree = rootGrid;
            cb.Template = cbTemplate;
            return cb;
        }

        public static ProgressBar CreateModernProgressBar(double height = 5, double initialValue = 0)
        {
            ThemeManager tm = ThemeManager.Instance;
            ProgressBar pb = new ProgressBar
            {
                Height = height,
                Minimum = 0,
                Maximum = 100,
                Value = initialValue
            };
            pb.SetBinding(ProgressBar.BackgroundProperty, new Binding("BorderBrush") { Source = tm });
            pb.SetBinding(ProgressBar.ForegroundProperty, new Binding("AccentBrush") { Source = tm });

            ControlTemplate template = new ControlTemplate(typeof(ProgressBar));
            FrameworkElementFactory rootGrid = new FrameworkElementFactory(typeof(Grid));

            FrameworkElementFactory track = new FrameworkElementFactory(typeof(Border), "PART_Track");
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(height / 2));
            track.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            rootGrid.AppendChild(track);

            FrameworkElementFactory indicator = new FrameworkElementFactory(typeof(Border), "PART_Indicator");
            indicator.SetValue(Border.CornerRadiusProperty, new CornerRadius(height / 2));
            indicator.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            indicator.SetBinding(Border.BackgroundProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            rootGrid.AppendChild(indicator);

            template.VisualTree = rootGrid;
            pb.Template = template;
            return pb;
        }

        public static CheckBox CreateModernCheckBox(string labelText, bool isChecked = true)
        {
            ThemeManager tm = ThemeManager.Instance;
            CheckBox cb = new CheckBox
            {
                Content = labelText,
                IsChecked = isChecked,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Cursor = Cursors.Hand,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            cb.SetBinding(CheckBox.ForegroundProperty, new Binding("TextMain") { Source = tm });

            ControlTemplate template = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory sp = new FrameworkElementFactory(typeof(StackPanel));
            sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            FrameworkElementFactory boxBorder = new FrameworkElementFactory(typeof(Border), "BoxBd");
            boxBorder.SetValue(Border.WidthProperty, 17.0);
            boxBorder.SetValue(Border.HeightProperty, 17.0);
            boxBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            boxBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            boxBorder.SetValue(Border.MarginProperty, new Thickness(0, 0, 8, 0));
            boxBorder.SetBinding(Border.BackgroundProperty, new Binding("InputBackground") { Source = tm });
            boxBorder.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { Source = tm });

            FrameworkElementFactory checkMark = new FrameworkElementFactory(typeof(Path), "CheckPath");
            checkMark.SetValue(Path.DataProperty, Geometry.Parse(GeomCheck));
            checkMark.SetValue(Path.WidthProperty, 10.0);
            checkMark.SetValue(Path.HeightProperty, 10.0);
            checkMark.SetValue(Path.StretchProperty, Stretch.Uniform);
            checkMark.SetValue(Path.FillProperty, Brushes.White);
            checkMark.SetValue(Path.VisibilityProperty, Visibility.Collapsed);
            boxBorder.AppendChild(checkMark);
            sp.AppendChild(boxBorder);

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            sp.AppendChild(cp);

            Trigger checkedTrig = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrig.Setters.Add(new Setter(Border.BackgroundProperty, new Binding("AccentBrush") { Source = tm }, "BoxBd"));
            checkedTrig.Setters.Add(new Setter(Border.BorderBrushProperty, new Binding("AccentBrush") { Source = tm }, "BoxBd"));
            checkedTrig.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "CheckPath"));
            template.Triggers.Add(checkedTrig);

            template.VisualTree = sp;
            cb.Template = template;
            return cb;
        }
    }
}
