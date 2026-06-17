// FILE: MauiProgram.cs [FIXED CS1061 AddDebug]

using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;

namespace MauiApp1
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();

            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // Inisialisasi database saat startup
            _ = DatabaseService.Instance.InitAsync();

#if DEBUG
            // FIX CS1061: Gunakan AddDebug() hanya jika package tersedia,
            // atau ganti dengan cara alternatif yang sudah built-in di MAUI
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
#endif

            return builder.Build();
        }
    }
}
