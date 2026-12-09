using HaelpMi.Core.Diagnostics;
using HaelpMi.UpdateService;
using Microsoft.Extensions.Hosting;

// Läuft als SYSTEM: Ein unbehandelter Fehler legt sonst die Update-Prüfung lahm, ohne dass eine Spur bleibt.
CrashLogger.InstallProcessWideHooks(nameof(HaelpMi.UpdateService), HaelpMi.Core.UpdateService.UpdateServicePaths.ForThisMachine().DataFolder);

if (args.Contains("--helper"))
{
    return HelperRunner.Run(afterRestart: args.Contains("--resume"));
}

var builder = Host.CreateApplicationBuilder(args);
// Der Name muss zu UpdateServicePaths.ServiceName und zum Installer passen.
builder.Services.AddWindowsService(options => options.ServiceName = HaelpMi.Core.UpdateService.UpdateServicePaths.ServiceName);
builder.Services.AddHostedService<UpdateServiceWorker>();

builder.Build().Run();
return 0;
