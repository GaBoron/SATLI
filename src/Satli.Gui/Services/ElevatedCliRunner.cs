using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal sealed class ElevatedCliRunner
{
    public async Task<CliRunResult> RunAsync(
        CliInvocation invocation,
        Action<SatliEvent>? onEvent,
        Action<string>? onDiagnostic)
    {
        var processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            throw new InvalidOperationException(UiText.Get("ElevatedWorkerPathUnknown"));
        }

        var pipeName = $"satli-elevated-{Guid.NewGuid():N}";
        using var pipe = CreatePipe(
            pipeName,
            WindowsIdentity.GetCurrent().User
                ?? throw new InvalidOperationException(UiText.Get("ElevatedWorkerUnknownUser")));
        var startInfo = new ProcessStartInfo
        {
            FileName = processPath,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = true,
            Verb = "runas",
        };
        startInfo.ArgumentList.Add(ElevatedCliWorker.ActivationArgument);
        startInfo.ArgumentList.Add(pipeName);

        onDiagnostic?.Invoke(UiText.Get("SteamWritesRequireElevation"));
        Process process;
        try
        {
            process = Process.Start(startInfo)
                ?? throw new InvalidOperationException(UiText.Get("ElevatedWorkerStartFailed"));
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException(UiText.Get("ElevationCancelled"), exception);
        }

        using (process)
        {
            await WaitForConnectionAsync(pipe, process);
            await ElevatedCliProtocol.WriteRequestAsync(pipe, invocation);
            ElevatedCliResponse response;
            try
            {
                response = await ElevatedCliProtocol.ReadResponseAsync(pipe);
            }
            catch (EndOfStreamException exception)
            {
                await process.WaitForExitAsync();
                throw new InvalidOperationException(
                    UiText.Format("ElevationResultMissing", process.ExitCode),
                    exception);
            }

            await process.WaitForExitAsync();
            foreach (var diagnostic in response.Diagnostics)
            {
                onDiagnostic?.Invoke(UiText.Format("ElevatedWorkerDiagnostic", diagnostic));
            }
            foreach (var satliEvent in response.Events)
            {
                onEvent?.Invoke(satliEvent);
            }
            return new CliRunResult(response.ExitCode, response.Events, response.StandardError);
        }
    }

    public static bool IsCurrentProcessElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static NamedPipeServerStream CreatePipe(
        string pipeName,
        SecurityIdentifier currentUser)
    {
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new PipeAccessRule(
            currentUser,
            PipeAccessRights.FullControl,
            AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(
            pipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            inBufferSize: 0,
            outBufferSize: 0,
            security);
    }

    private static async Task WaitForConnectionAsync(
        NamedPipeServerStream pipe,
        Process process)
    {
        var connection = pipe.WaitForConnectionAsync();
        var exit = process.WaitForExitAsync();
        var completed = await Task.WhenAny(connection, exit);
        if (completed == exit && !pipe.IsConnected)
        {
            throw new InvalidOperationException(
                UiText.Format("ElevationWorkerEarlyExit", process.ExitCode));
        }
        await connection;
    }
}
