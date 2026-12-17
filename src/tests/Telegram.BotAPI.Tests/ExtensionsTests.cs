// Copyright (c) 2026 Quetzal Rivera.
// Licensed under the MIT License, See LICENCE in the project root for license information.

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Telegram.BotAPI.Extensions;
using Telegram.BotAPI.GettingUpdates;

namespace Telegram.BotAPI.Tests;

public sealed class ExtensionsTests
{
    [Theory]
    [InlineData(
        @"{""update_id"":1,""message"":{""message_id"":1,""date"":1,""chat"":{""id"":1,""type"":""private""},""text"":""test""}}",
        "message"
    )]
    [InlineData(
        @"{""update_id"":1,""edited_message"":{""message_id"":1,""date"":1,""chat"":{""id"":1,""type"":""private""},""text"":""test""}}",
        "edited_message"
    )]
    public void GetUpdateType(string jsonUpdate, string updateType)
    {
        var update = JsonSerializer.Deserialize<Update>(jsonUpdate);
        var uType = update?.GetUpdateType();
        Assert.Equal(uType, updateType);
    }

    [Fact]
    public void BuildInlineKeyboard()
    {
        InlineKeyboardButton[][] keyboard = new InlineKeyboardBuilder()
            .AppendUrl("Google", "https://www.google.com")
            .AppendCallbackData("Callback", "callback")
            .AppendWebApp("WebApp", new WebAppInfo("https://www.google.com"))
            .AppendLoginUrl("Login", new LoginUrl("https://www.google.com"))
            .AppendRow()
            .AppendUrl("Google", "https://www.google.com");

        Assert.Equal(2, keyboard.Length);
        Assert.Equal(4, keyboard[0].Length);
        Assert.Single(keyboard[1]);

        var json = JsonSerializer.Serialize(
            keyboard,
            new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            }
        );
        Assert.Equal(
            @"[[{""text"":""Google"",""url"":""https://www.google.com""},{""text"":""Callback"",""callback_data"":""callback""},{""text"":""WebApp"",""web_app"":{""url"":""https://www.google.com""}},{""text"":""Login"",""login_url"":{""url"":""https://www.google.com""}}],[{""text"":""Google"",""url"":""https://www.google.com""}]]",
            json
        );
    }

    [Theory]
    [InlineData("/note first line\nsecond line", 0, "note", "first line\nsecond line")]
    [InlineData("Use /help to see the commands", 4, null, null)]
    public async Task HandleCommandMessage(
        string text,
        int commandOffset,
        string? expectedCommandName,
        string? expectedArgs
    )
    {
        var update = new Update
        {
            UpdateId = 1,
            Message = new Message
            {
                MessageId = 1,
                Date = 1,
                Chat = new Chat { Id = 1, Type = "private" },
                Text = text,
                Entities =
                [
                    new MessageEntity
                    {
                        Type = "bot_command",
                        Offset = commandOffset,
                        Length = 5,
                    },
                ],
            },
        };

        var handler = new CommandRecorder();
        handler.OnUpdate(update);
        Assert.Null(handler.Exception);
        Assert.Equal(expectedCommandName, handler.CommandName);
        Assert.Equal(expectedArgs, handler.Args);

        var asyncHandler = new CommandRecorder();
        await asyncHandler.OnUpdateAsync(update);
        Assert.Null(asyncHandler.Exception);
        Assert.Equal(expectedCommandName, asyncHandler.CommandName);
        Assert.Equal(expectedArgs, asyncHandler.Args);
    }

    [Fact]
    public void BuildInlineKeyboardWithDisabledButton()
    {
        InlineKeyboardButton[][] keyboard = new InlineKeyboardBuilder().AppendDisabled("Disabled");

        var json = JsonSerializer.Serialize(
            keyboard,
            new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            }
        );
        Assert.Equal(@"[[{""text"":""Disabled"",""disabled"":{}}]]", json);
    }

    [Fact]
    public void BuildReplyKeyboardWithRequestManagedBotButton()
    {
        KeyboardButton[][] keyboard = new ReplyKeyboardBuilder()
            .AppendRequestManagedBot("Manage", 7)
            .AppendRequestManagedBot(
                "Manage named",
                new KeyboardButtonRequestManagedBot { RequestId = 9, SuggestedName = "My bot" }
            );

        Assert.Equal(2, keyboard.Single().Count());

        var json = JsonSerializer.Serialize(
            keyboard,
            new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            }
        );
        Assert.Equal(
            @"[[{""text"":""Manage"",""request_managed_bot"":{""request_id"":7}},{""text"":""Manage named"",""request_managed_bot"":{""request_id"":9,""suggested_name"":""My bot""}}]]",
            json
        );
    }

    [Theory]
    [InlineData("blockquote", "<blockquote>quote</blockquote>")]
    [InlineData("expandable_blockquote", "<blockquote expandable>quote</blockquote>")]
    public void FormatBlockquoteEntities(string entityType, string expectedHtml)
    {
        var html = HtmlTextFormatter.FromEntities(
            "quote",
            [
                new MessageEntity
                {
                    Type = entityType,
                    Offset = 0,
                    Length = 5,
                },
            ]
        );
        Assert.Equal(expectedHtml, html);
    }

    [Fact]
    public async Task DispatchNewUpdateKinds()
    {
        var updates = new Dictionary<string, Update>
        {
            ["guest_message"] = new Update
            {
                UpdateId = 1,
                GuestMessage = new Message
                {
                    MessageId = 1,
                    Date = 1,
                    Chat = new Chat { Id = 1, Type = "private" },
                },
            },
            ["widget_query"] = new Update { UpdateId = 2, WidgetQuery = new WidgetQuery() },
            ["shared_widget_query"] = new Update
            {
                UpdateId = 3,
                SharedWidgetQuery = new SharedWidgetQuery(),
            },
            ["managed_bot"] = new Update { UpdateId = 4, ManagedBot = new ManagedBotUpdated() },
            ["subscription"] = new Update
            {
                UpdateId = 5,
                Subscription = new BotSubscriptionUpdated(),
            },
            ["stopped_message_generation"] = new Update
            {
                UpdateId = 6,
                StoppedMessageGeneration = new MessageGenerationStopped(),
            },
            ["purchased_paid_media"] = new Update
            {
                UpdateId = 7,
                PurchasedPaidMedia = new PaidMediaPurchased(),
            },
        };

        foreach (var (expectedKind, update) in updates)
        {
            var syncHandler = new UpdateKindRecorder();
            syncHandler.OnUpdate(update);
            Assert.Null(syncHandler.Exception);
            Assert.Equal([expectedKind], syncHandler.Kinds);

            var asyncHandler = new UpdateKindRecorder();
            await asyncHandler.OnUpdateAsync(update);
            Assert.Null(asyncHandler.Exception);
            Assert.Equal([expectedKind], asyncHandler.Kinds);
        }
    }

    private sealed class UpdateKindRecorder : SimpleUpdateHandlerBase
    {
        public List<string> Kinds { get; } = [];
        public Exception? Exception { get; private set; }

        protected override Task OnGuestMessageAsync(
            Message guestMessage,
            CancellationToken cancellationToken = default
        )
        {
            this.Kinds.Add("guest_message");
            return Task.CompletedTask;
        }

        protected override Task OnWidgetQueryAsync(
            WidgetQuery widgetQuery,
            CancellationToken cancellationToken = default
        )
        {
            this.Kinds.Add("widget_query");
            return Task.CompletedTask;
        }

        protected override Task OnSharedWidgetQueryAsync(
            SharedWidgetQuery sharedWidgetQuery,
            CancellationToken cancellationToken = default
        )
        {
            this.Kinds.Add("shared_widget_query");
            return Task.CompletedTask;
        }

        protected override Task OnManagedBotAsync(
            ManagedBotUpdated managedBot,
            CancellationToken cancellationToken = default
        )
        {
            this.Kinds.Add("managed_bot");
            return Task.CompletedTask;
        }

        protected override Task OnSubscriptionAsync(
            BotSubscriptionUpdated subscription,
            CancellationToken cancellationToken = default
        )
        {
            this.Kinds.Add("subscription");
            return Task.CompletedTask;
        }

        protected override Task OnStoppedMessageGenerationAsync(
            MessageGenerationStopped stoppedMessageGeneration,
            CancellationToken cancellationToken = default
        )
        {
            this.Kinds.Add("stopped_message_generation");
            return Task.CompletedTask;
        }

        protected override Task OnPurchasedPaidMediaAsync(
            PaidMediaPurchased purchasedPaidMedia,
            CancellationToken cancellationToken = default
        )
        {
            this.Kinds.Add("purchased_paid_media");
            return Task.CompletedTask;
        }

        protected override Task OnExceptionAsync(
            Exception exp,
            CancellationToken cancellationToken = default
        )
        {
            this.Exception = exp;
            return Task.CompletedTask;
        }
    }

    private sealed class CommandRecorder : SimpleUpdateHandlerBase
    {
        public string? CommandName { get; private set; }
        public string? Args { get; private set; }
        public Exception? Exception { get; private set; }

        protected override Task OnCommandAsync(
            Message message,
            string commandName,
            string args,
            CancellationToken cancellationToken = default
        )
        {
            this.CommandName = commandName;
            this.Args = args;
            return Task.CompletedTask;
        }

        protected override Task OnExceptionAsync(
            Exception exp,
            CancellationToken cancellationToken = default
        )
        {
            this.Exception = exp;
            return Task.CompletedTask;
        }
    }
}
