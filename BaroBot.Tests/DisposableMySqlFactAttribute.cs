// -----------------------------------------------------------------------
// <copyright file="DisposableMySqlFactAttribute.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using Xunit;

/// <summary>
/// Enables a MySQL integration test only when the disposable test schema is explicitly selected.
/// </summary>
public sealed class DisposableMySqlFactAttribute : FactAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DisposableMySqlFactAttribute"/> class.
    /// </summary>
    public DisposableMySqlFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BAROBOT_RUN_MYSQL_TESTS") != "1" ||
            Environment.GetEnvironmentVariable("BAROBOT_DATABASE_NAME") != "barobot_tests")
            Skip = "Requires BAROBOT_RUN_MYSQL_TESTS=1 and a disposable barobot_tests schema.";
    }
}
