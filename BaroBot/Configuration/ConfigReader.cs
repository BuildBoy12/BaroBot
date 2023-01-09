// -----------------------------------------------------------------------
// <copyright file="ConfigReader.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Configuration;

using System.Text.Json;
using BaroBot.API;

/// <summary>
/// Handles the parsing of the config file.
/// </summary>
public static class ConfigReader
{
    /// <summary>
    /// Generates a <see cref="BotConfig"/> object from the config file.
    /// </summary>
    /// <returns>The read config.</returns>
    public static BotConfig Read()
    {
        const string path = "config.json";

        BotConfig config;
        if (!File.Exists(path))
        {
            Log.Warn($"Config not found, generating at path {path}");

            config = new BotConfig();
            WriteToFile(path, config);
            return config;
        }

        config = JsonSerializer.Deserialize<BotConfig>(File.ReadAllText(path))!;
        WriteToFile(path, config);
        return config;
    }

    private static void WriteToFile(string path, BotConfig config)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(config, options: new JsonSerializerOptions
        {
            WriteIndented = true,
        }));
    }
}