// -----------------------------------------------------------------------
// <copyright file="Config.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot;

using BaroBot.API;
using BaroBot.Configs;
using YamlDotNet.Serialization;

/// <summary>
/// Handles configuration options that the end user sets.
/// </summary>
public class Config
{
    private static readonly ISerializer Serializer = new SerializerBuilder().Build();
    private static readonly IDeserializer Deserializer = new DeserializerBuilder().Build();

    /// <summary>
    /// Gets or sets the discord token to login with.
    /// </summary>
    public string DiscordToken { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the path to the local database file.
    /// </summary>
    public string DatabaseFile { get; set; } = "BaroBot.db";

    /// <summary>
    /// Gets or sets configs related to message logging.
    /// </summary>
    public MessageLoggingConfig MessageLogging { get; set; } = new();

    /// <summary>
    /// Gets or sets the available names for rented channels to generate with.
    /// </summary>
    public List<string> RentNames { get; set; } = new()
    {
        "{0}'s Room",
        "Casa de {0}",
        "{0}'s Safety Closet",
        "{0}'s Special Hell",
        "{0}'s Stash",
        "{0}'s Hidey Hole",
        "Taco",
    };

    /// <summary>
    /// Generates a <see cref="Config"/> object from the config file.
    /// </summary>
    /// <returns>The generated config.</returns>
    public static Config Generate()
    {
        const string path = "config.yml";
        if (!File.Exists(path))
        {
            Log.Warn("Config not found, generating.");
            File.WriteAllText(path, Serializer.Serialize(new Config()));
        }

        Config config = Deserializer.Deserialize<Config>(File.ReadAllText(path));
        File.WriteAllText(path, Serializer.Serialize(config));
        return config;
    }
}