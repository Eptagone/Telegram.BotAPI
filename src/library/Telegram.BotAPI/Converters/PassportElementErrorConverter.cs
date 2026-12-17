// Copyright (c) 2026 Quetzal Rivera.
// Licensed under the MIT License, See LICENCE in the project root for license information.
//* This file is auto-generated. Don't edit it manually!

using Telegram.BotAPI.TelegramPassport;

namespace Telegram.BotAPI.Converters;

/// <summary>
/// Converts an <see cref="PassportElementError"/> to or from JSON.
/// </summary>
public sealed class PassportElementErrorConverter : DiscriminatorJsonConverter<PassportElementError>
{
    /// <inheritdoc />
    public override string PropertyName => PropertyNames.Type;
}
