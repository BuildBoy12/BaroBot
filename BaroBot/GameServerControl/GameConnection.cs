// -----------------------------------------------------------------------
// <copyright file="GameConnection.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GameServerControl;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

/// <summary>Exchanges a bounded JSON frame with a pinned, forced-command OpenSSH endpoint.</summary>
internal static class GameConnection
{
    /// <summary>Builds the transport using inventory settings only. No remote shell command is supplied.</summary>
    /// <param name="target">The authorized server connection settings.</param>
    /// <returns>The OpenSSH process configuration with redirected standard streams.</returns>
    internal static ProcessStartInfo Build(GameTarget target)
    {
        var start = new ProcessStartInfo
        {
            FileName = OperatingSystem.IsWindows()
                ? Path.Combine(Environment.SystemDirectory, "OpenSSH", "ssh.exe")
                : "/usr/bin/ssh",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        if (OperatingSystem.IsLinux())
            start.Environment.Clear();

        string[] options =
        [
            "-F", "none", "-T", "-o", "BatchMode=yes", "-o", "IdentitiesOnly=yes",
            "-o", "IdentityFile=none", "-o", "IdentityAgent=none", "-o", "ClearAllForwardings=yes", "-o", "ConnectTimeout=5",
            "-o", "StrictHostKeyChecking=yes", "-o", "UpdateHostKeys=no", "-o", "GlobalKnownHostsFile=none",
            "-o", $"UserKnownHostsFile={target.KnownHostsPath}", "-i", target.KeyPath,
            "-p", target.Port.ToString(CultureInfo.InvariantCulture), $"barolink@{target.Address}",
        ];
        foreach (string option in options)
            start.ArgumentList.Add(option);

        return start;
    }

    /// <summary>Transmits JSON on standard input and bounds connection time and response size.</summary>
    /// <param name="target">The authorized host and key pair.</param>
    /// <param name="packet">The serialized operation without a line terminator.</param>
    /// <returns>A sanitized response or an indication that the outcome is unknown.</returns>
    internal static async Task<string> SendAsync(GameTarget target, string packet)
    {
        if (!File.Exists(target.KeyPath) || !File.Exists(target.KnownHostsPath))
            return "The game host credentials are unavailable. Contact the bot operator.";

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(14));
        using var process = new Process { StartInfo = Build(target) };
        bool started = false;
        try
        {
            started = process.Start();
            if (!started)
                return GameProtocol.Unknown;

            var token = deadline.Token;
            var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null, token);
            byte[] data = Encoding.UTF8.GetBytes(packet + "\n");
            await process.StandardInput.BaseStream.WriteAsync(data, token);
            process.StandardInput.Close();
            byte[] reply = new byte[1025];
            int count = await process.StandardOutput.BaseStream.ReadAtLeastAsync(reply, reply.Length, false, token);
            if (count is 0 or > 1024)
                return GameProtocol.Unknown;

            await process.WaitForExitAsync(token);
            await errors;
            return process.ExitCode == 0 ? Describe(Encoding.UTF8.GetString(reply, 0, count)) : GameProtocol.Unknown;
        }
        catch (Exception error) when (error is IOException or Win32Exception or InvalidOperationException or
            OperationCanceledException or JsonException or KeyNotFoundException or FormatException)
        {
            return GameProtocol.Unknown;
        }
        finally
        {
            if (started && !process.HasExited)
            {
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException)
                {
                    // The connection closed before the termination request.
                }
            }
        }
    }

    /// <summary>Formats the bounded reply through the shared game protocol.</summary>
    /// <param name="json">The game host response.</param>
    /// <returns>A validated, private operational message.</returns>
    internal static string Describe(string json) => GameProtocol.Describe(json);
}
