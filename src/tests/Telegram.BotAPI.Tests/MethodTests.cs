// Copyright (c) 2026 Quetzal Rivera.
// Licensed under the MIT License, See LICENCE in the project root for license information.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Telegram.BotAPI.Tests;

public sealed class MethodTests
{
    [Fact]
    public void SendMessageWithNullClient()
    {
        Assert.Throws<ArgumentNullException>(() =>
        {
            AvailableMethodsExtensions.SendMessage(null, "Hello World");
        });
    }

    [Fact]
    public async Task MultipartFieldsUseInvariantCulture()
    {
        var handler = new CaptureHandler();
        var client = new TelegramBotClient(
            new TelegramBotClientOptions("TOKEN", new HttpClient(handler))
        );
        var previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
        try
        {
            var args = new SendPhotoArgs(new InputFile(new byte[] { 1, 2, 3 }, "photo.jpg"))
            {
                ChatId = -1001234567890,
            };
            await client.SendPhotoAsync(args);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        Assert.Equal("-1001234567890", handler.Fields["chat_id"]);
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public Dictionary<string, string> Fields { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.Content is MultipartFormDataContent multipart)
            {
                foreach (var part in multipart.Where(p => p is StringContent))
                {
                    var name = part.Headers.ContentDisposition!.Name!.Trim('"');
                    this.Fields[name] = await part.ReadAsStringAsync(cancellationToken);
                }
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    @"{""ok"":true,""result"":{""message_id"":1,""date"":1,""chat"":{""id"":-1001234567890,""type"":""supergroup""}}}",
                    System.Text.Encoding.UTF8,
                    "application/json"
                ),
            };
        }
    }
}
