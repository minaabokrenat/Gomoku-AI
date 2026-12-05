using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GomokuAIProject.Tests.Infrastructure
{
    /// <summary>
    /// Browser-like client: keeps cookies and sends anti-forgery tokens the way the
    /// real pages (forms and game.js) do.
    /// </summary>
    public sealed class GameClient
    {
        private static readonly Regex TokenRegex = new(
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"",
            RegexOptions.Compiled);

        private string? _moveToken;

        public GameClient(HttpClient http)
        {
            Http = http;
        }

        public HttpClient Http { get; }

        public async Task<string> GetTokenAsync(string url)
        {
            string html = await Http.GetStringAsync(url);
            Match match = TokenRegex.Match(html);

            Assert.True(match.Success, $"No anti-forgery token found on {url}");

            return WebUtility.HtmlDecode(match.Groups[1].Value);
        }

        public async Task<HttpResponseMessage> PostFormAsync(string url, string tokenPage, Dictionary<string, string> fields)
        {
            var values = new Dictionary<string, string>(fields)
            {
                ["__RequestVerificationToken"] = await GetTokenAsync(tokenPage)
            };

            return await Http.PostAsync(url, new FormUrlEncodedContent(values));
        }

        public Task<HttpResponseMessage> RegisterAsync(string fullName, string email, string password)
        {
            return PostFormAsync("/Account/Register", "/Account/Register", new()
            {
                ["FullName"] = fullName,
                ["Email"] = email,
                ["Password"] = password,
                ["ConfirmPassword"] = password
            });
        }

        public Task<HttpResponseMessage> LoginAsync(string email, string password)
        {
            return PostFormAsync("/Account/Login", "/Account/Login", new()
            {
                ["Email"] = email,
                ["Password"] = password
            });
        }

        /// <summary>Opens the board page (as the browser does) and keeps its anti-forgery token.</summary>
        public async Task<string> OpenBoardAsync(string difficulty = "Easy")
        {
            string url = $"/Games/Board?difficulty={difficulty}";
            _moveToken = await GetTokenAsync(url);

            return await Http.GetStringAsync(url);
        }

        public async Task<MoveResult> MoveAsync(int? gameId, int row, int col, string difficulty = "Easy", object? extra = null)
        {
            var body = new Dictionary<string, object?>
            {
                ["gameId"] = gameId,
                ["row"] = row,
                ["col"] = col,
                ["difficulty"] = difficulty
            };

            if (extra != null)
            {
                foreach (var property in extra.GetType().GetProperties())
                {
                    body[property.Name] = property.GetValue(extra);
                }
            }

            return await PostMoveRawAsync(JsonSerializer.Serialize(body));
        }

        public async Task<MoveResult> PostMoveRawAsync(string json, bool includeToken = true)
        {
            if (includeToken && _moveToken == null)
            {
                await OpenBoardAsync();
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, "/Moves/MakeMove")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };

            if (includeToken)
            {
                request.Headers.Add("RequestVerificationToken", _moveToken);
            }

            HttpResponseMessage response = await Http.SendAsync(request);
            string text = await response.Content.ReadAsStringAsync();

            JsonElement? json2 = null;

            if (response.Content.Headers.ContentType?.MediaType == "application/json" && text.Length > 0)
            {
                json2 = JsonDocument.Parse(text).RootElement.Clone();
            }

            return new MoveResult(response.StatusCode, json2);
        }
    }

    public sealed record MoveResult(HttpStatusCode Status, JsonElement? Json)
    {
        public JsonElement Body => Json ?? throw new InvalidOperationException($"Response ({Status}) has no JSON body.");

        public int GameId => Body.GetProperty("gameId").GetInt32();

        public bool GameOver => Body.GetProperty("gameOver").GetBoolean();

        public string Winner => Body.GetProperty("winner").GetString()!;

        public string Message => Body.GetProperty("message").GetString()!;

        public string[][] Board => Body.GetProperty("board").Deserialize<string[][]>()!;

        public int Count(string symbol) => Board.Sum(row => row.Count(cell => cell == symbol));
    }
}
