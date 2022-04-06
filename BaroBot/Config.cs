// -----------------------------------------------------------------------
// <copyright file="Config.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot
{
    using System.ComponentModel;
    using System.IO;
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
        /// Gets or sets the character(s) that a message must start with to be considered a command.
        /// </summary>
        [Description("The character(s) that a message must start with to be considered a command.")]
        public string Prefix { get; set; } = "!";

        /// <summary>
        /// Gets or sets a value indicating whether debug messages should be sent.
        /// </summary>
        [Description("Indicates whether debug messages should be sent.")]
        public bool Debug { get; set; } = false;

        /// <summary>
        /// Gets or sets the token to sign into discord with.
        /// </summary>
        [Description("The token to sign into discord with.")]
        public string DiscordToken { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets all discord roles considered to be staff that should have access to administrative actions.
        /// </summary>
        [Description("All discord roles considered to be staff that should have access to administrative actions.")]
        public ulong[] StaffRoles { get; set; } =
        {
            00000,
        };

        /// <summary>
        /// Gets or sets all discord user ids considered to be staff that should have access to administrative actions.
        /// </summary>
        [Description("All discord user ids considered to be staff that should have access to administrative actions.")]
        public ulong[] StaffUsers { get; set; } =
        {
            00000,
        };

        /// <summary>
        /// Gets or sets miscellaneous translations.
        /// </summary>
        public Translations Translations { get; set; } = new Translations();

        /// <summary>
        /// Gets or sets all command translations.
        /// </summary>
        public Configs.Commands Commands { get; set; } = new Configs.Commands();

        /// <summary>
        /// Gets or sets all configs related to message logging.
        /// </summary>
        public MessageLogging MessageLogging { get; set; } = new MessageLogging();

        /// <summary>
        /// Gets or sets all renting configs.
        /// </summary>
        public Renting Renting { get; set; } = new Renting();

        /// <summary>
        /// Generates a <see cref="Config"/> object from the config file.
        /// </summary>
        /// <returns>The generated config.</returns>
        public static Config Generate()
        {
            const string path = "config.yml";
            if (!File.Exists(path))
            {
                Logger.Warn("Config not found, generating.");
                File.WriteAllText(path, Serializer.Serialize(new Config()));
            }

            Config config = Deserializer.Deserialize<Config>(File.ReadAllText(path));
            File.WriteAllText(path, Serializer.Serialize(config));
            return config;
        }
    }
}