using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Utils.Wpf.Extensions.Framework
{
    public static class VisualExtension
    {
       
        public static BitmapSource TakeVisualAsBitmap(this Visual visual, int dpi = 96)
        {
            var size = new Size( 1, 1 );

            if (visual is FrameworkElement frameworkElement)
            {
                frameworkElement.Measure( new Size( double.PositiveInfinity, double.PositiveInfinity ) );
                frameworkElement.Arrange( new Rect( frameworkElement.DesiredSize ) );

                size = frameworkElement.DesiredSize;
            }

            var width = (int)size.Width;
            var height = (int)size.Height;

            if (width <= 0 || height <= 0)
            {
                width = 1;
                height = 1;
            }

            double dpiScale = dpi / 96.0;
            var renderTargetBitmap = new RenderTargetBitmap(
                (int)(width * dpiScale),
                (int)(height * dpiScale),
                dpi, dpi,
                PixelFormats.Pbgra32 );


            var drawingVisual = new DrawingVisual();
            using (var drawingContext = drawingVisual.RenderOpen())
            {
                drawingContext.DrawRectangle( Brushes.White, null, new Rect( 0, 0, width, height ) );

                var visualBrush = new VisualBrush( visual );
                drawingContext.DrawRectangle( visualBrush, null, new Rect( 0, 0, width, height ) );
            }
            renderTargetBitmap.Render( drawingVisual );

            return renderTargetBitmap;
        }

        
        public static BitmapSource TakeVisualAsBitmap(this Visual visual, int dpi = 96, bool isRenderSize = false)
        {
            var size = new Size( 1, 1 );

            if (visual is FrameworkElement frameworkElement)
            {
                size = isRenderSize ? frameworkElement.RenderSize : frameworkElement.DesiredSize;
            }

            var width = (int)size.Width;
            var height = (int)size.Height;

            if (width <= 0 || height <= 0)
            {
                width = 1;
                height = 1;
            }


            double dpiScale = dpi / 96.0;
            var renderTargetBitmap = new RenderTargetBitmap(
                (int)(width * dpiScale),
                (int)(height * dpiScale),
                dpi, dpi,
                PixelFormats.Pbgra32 );

            var drawingVisual = new DrawingVisual();
            using (var drawingContext = drawingVisual.RenderOpen())
            {
                drawingContext.DrawRectangle( Brushes.White, null, new Rect( 0, 0, width, height ) );

                var visualBrush = new VisualBrush( visual );
                drawingContext.DrawRectangle( visualBrush, null, new Rect( 0, 0, width, height ) );
            }


            renderTargetBitmap.Render( drawingVisual );
            return renderTargetBitmap;
        }

        
        public static void TakeScreenshotPutToClipboard(this Visual visual, int dpi = 96, bool renderBased = false)
        {
            using (var stream = new MemoryStream())
            {
                var bitmapSource = visual.TakeVisualAsBitmap( dpi, renderBased );
                bitmapSource.WriteToStream( stream );

                stream.Seek( 0, SeekOrigin.Begin );

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = stream;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();

                // Copy the BitmapImage to the clipboard
                System.Windows.Clipboard.SetImage( bitmap );
            }

        }
       
        public static void SaveAsPng(this BitmapSource bitmapSource, string filePath)
        {
            if (string.IsNullOrEmpty( filePath ) || bitmapSource is null) throw new ArgumentNullException();

            if (!filePath.EndsWith( ".png" )) throw new ArgumentException( "File path must contain a valid \"png\" file path." );

            using (var fileStream = new FileStream( filePath, FileMode.Create ))
            {
                var pngEncoder = new PngBitmapEncoder();
                pngEncoder.Frames.Add( BitmapFrame.Create( bitmapSource ) );
                pngEncoder.Save( fileStream );
            }
        }

       
        public static void WriteToStream(this BitmapSource bitmapSource, Stream stream)
        {
            var pngBitmapEncoder = new PngBitmapEncoder();
            pngBitmapEncoder.Frames.Add( BitmapFrame.Create( bitmapSource ) );
            pngBitmapEncoder.Save( stream );
        }

        
        public static BitmapSource ScaleImage(BitmapSource source, double scaleX, double scaleY)
        {
            TransformedBitmap transformedBitmap = new TransformedBitmap();
            transformedBitmap.BeginInit();
            transformedBitmap.Source = source;
            transformedBitmap.Transform = new ScaleTransform( scaleX, scaleY );
            transformedBitmap.EndInit();

            return transformedBitmap;
        }

    }
}
