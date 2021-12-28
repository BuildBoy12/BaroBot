// -----------------------------------------------------------------------
// <copyright file="Category.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading.Tasks;
    using BaroBot.Services;
    using Discord.Rest;
    using Discord.WebSocket;
    using Newtonsoft.Json;

    /// <summary>
    /// Represents a generated category.
    /// </summary>
    [Serializable]
    public class Category
    {
        private const string FileName = "CreatedCategories.json";
        private static List<Category> categories;

        /// <summary>
        /// Initializes a new instance of the <see cref="Category"/> class.
        /// </summary>
        public Category()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Category"/> class.
        /// </summary>
        /// <param name="category">The created category.</param>
        /// <param name="role">The role correlated with the category.</param>
        public Category(RestCategoryChannel category, RestRole role)
        {
            Name = category.Name;
            GuildId = category.GuildId;
            CategoryId = category.Id;
            RoleId = role.Id;
        }

        /// <summary>
        /// Gets or sets name of the category.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Gets or sets the id of the guild the category was created in.
        /// </summary>
        public ulong GuildId { get; set; }

        /// <summary>
        /// Gets or sets the id of the category.
        /// </summary>
        public ulong CategoryId { get; set; }

        /// <summary>
        /// Gets or sets the id of the role.
        /// </summary>
        public ulong RoleId { get; set; }

        /// <summary>
        /// Reads all categories from file.
        /// </summary>
        public static void Read()
        {
            if (!File.Exists(FileName))
                File.Create(FileName).Close();

            categories = JsonConvert.DeserializeObject<List<Category>>(File.ReadAllText(FileName)) ?? new List<Category>();
        }

        /// <summary>
        /// Writes all cached categories to file.
        /// </summary>
        public static void Write()
        {
            if (!File.Exists(FileName))
                File.Create(FileName).Close();

            File.WriteAllText(FileName, JsonConvert.SerializeObject(categories));
        }

        /// <summary>
        /// Adds a new persistant category to track.
        /// </summary>
        /// <param name="category">The category to save.</param>
        /// <param name="restRole">The role correlated with the category.</param>
        public static void Add(RestCategoryChannel category, RestRole restRole)
        {
            categories.Add(new Category(category, restRole));
            Write();
        }

        /// <summary>
        /// Gets a category based off of the provided name.
        /// </summary>
        /// <param name="name">The name of the category.</param>
        /// <returns>The found category, or null if one is not found.</returns>
        public static Category Get(string name)
        {
            foreach (Category category in categories)
            {
                if (string.Equals(name, category.Name, StringComparison.OrdinalIgnoreCase))
                    return category;
            }

            return null;
        }

        /// <summary>
        /// Returns all stored category instances.
        /// </summary>
        /// <returns>All category instances.</returns>
        public static IReadOnlyCollection<Category> GetAll() => categories.AsReadOnly();

        /// <summary>
        /// Deletes the category and all the channels within it.
        /// </summary>
        /// <returns>Whether the category was successfully wiped.</returns>
        public async Task<bool> DeleteAsync()
        {
            SocketGuild guild = Startup.Client.GetGuild(GuildId);
            if (guild == null)
            {
                Logger.Error("Unable to find guild!");
                return false;
            }

            SocketRole role = guild.GetRole(RoleId);
            if (role == null)
            {
                Logger.Error("Unable to find role!");
                return false;
            }

            await role.DeleteAsync();

            SocketCategoryChannel category = guild.GetCategoryChannel(CategoryId);
            if (category == null)
            {
                Logger.Error("Unable to find category!");
                return false;
            }

            foreach (SocketGuildChannel channel in category.Channels)
                await channel.DeleteAsync();

            await category.DeleteAsync();
            categories.Remove(this);
            Write();
            return true;
        }
    }
}