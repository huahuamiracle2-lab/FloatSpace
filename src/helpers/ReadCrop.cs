using System;
using System.IO;
using System.Text;
using Windows.Foundation;
using System.Threading;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.Globalization;

// One cropped PNG via stdin. No filesystem or network access.
class ReadCrop {
    static int Main() {
        try {
            Console.OutputEncoding = new UTF8Encoding(false);
            Console.Write(Read());
            return 0;
        } catch {return 1;}
    }
    static T Finish<T>(IAsyncOperation<T> op) {
        while (op.Status == AsyncStatus.Started) Thread.Sleep(5);
        return op.GetResults();
    }
    static string Read() {
        var engine = OcrEngine.TryCreateFromLanguage(new Language("zh-Hans-CN")) ?? OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null) throw new Exception();
        using(var source = new MemoryStream()) {
            Console.OpenStandardInput().CopyTo(source);
            source.Position = 0;
            using(var input = new InMemoryRandomAccessStream()) {
                using(var writer = new DataWriter(input)) {
                    writer.WriteBytes(source.ToArray());
                    Finish<uint>(writer.StoreAsync());
                    writer.DetachStream();
                }
                input.Seek(0);
                var decoder = Finish(BitmapDecoder.CreateAsync(input));
                using(var bitmap = Finish(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied))) {
                    var result = Finish(engine.RecognizeAsync(bitmap));
                    var text = new StringBuilder();
                    foreach(var line in result.Lines) text.AppendLine(line.Text);
                    return text.ToString().Trim();
                }
            }
        }
    }
}
