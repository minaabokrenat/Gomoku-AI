using System.Net;
using GomokuAIProject.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GomokuAIProject.Tests.Integration
{
    public class AccountTests : IClassFixture<GomokuWebApplicationFactory>
    {
        private readonly GomokuWebApplicationFactory _factory;

        public AccountTests(GomokuWebApplicationFactory factory)
        {
            _factory = factory;
        }

        private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

        [Fact]
        public async Task Register_WithValidData_SignsTheUserIn_WithAHardenedCookie()
        {
            GameClient client = _factory.CreateGameClient();

            HttpResponseMessage response = await client.RegisterAsync("Ada Player", NewEmail(), "password123");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/Games/Board", response.Headers.Location?.OriginalString);

            string authCookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("Gomoku.Auth="));
            Assert.Contains("httponly", authCookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=lax", authCookie, StringComparison.OrdinalIgnoreCase);

            string board = await client.Http.GetStringAsync("/Games/Board");
            Assert.Contains("Hello, Ada Player", board);
            Assert.Contains("Player: Ada Player", board);
        }

        [Fact]
        public async Task Register_StoresAHashedPassword_AndANormalizedEmail()
        {
            string email = NewEmail();
            GameClient client = _factory.CreateGameClient();

            await client.RegisterAsync("Hash Check", "  " + email.ToUpperInvariant() + " ", "password123");

            var user = await _factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Email == email));
            Assert.NotEqual("password123", user.PasswordHash);
            Assert.DoesNotContain("password123", user.PasswordHash);
            Assert.True(user.PasswordHash.Length > 40);
        }

        [Theory]
        [InlineData("short1")]       // too short
        [InlineData("abcdefghij")]   // no digit
        [InlineData("1234567890")]   // no letter
        public async Task Register_RejectsWeakPasswords(string password)
        {
            string email = NewEmail();
            GameClient client = _factory.CreateGameClient();

            HttpResponseMessage response = await client.RegisterAsync("Weak Password", email, password);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(await _factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == email)));
        }

        [Fact]
        public async Task Register_RejectsADuplicateEmail_RegardlessOfCase()
        {
            string email = NewEmail();
            await _factory.CreateGameClient().RegisterAsync("First", email, "password123");

            HttpResponseMessage response = await _factory.CreateGameClient().RegisterAsync("Second", email.ToUpperInvariant(), "password123");
            string html = await response.Content.ReadAsStringAsync();

            Assert.Contains("This email is already registered.", html);
            Assert.Equal(1, await _factory.WithDbAsync(db => db.Users.CountAsync(u => u.Email == email)));
        }

        [Fact]
        public async Task Register_RejectsTheReservedDemoPlayerEmail()
        {
            HttpResponseMessage response = await _factory.CreateGameClient().RegisterAsync("Impostor", "demo@gomoku.local", "password123");
            string html = await response.Content.ReadAsStringAsync();

            Assert.Contains("This email address is reserved.", html);
        }

        [Fact]
        public async Task Login_WithCorrectCredentials_SignsIn()
        {
            string email = NewEmail();
            await _factory.CreateGameClient().RegisterAsync("Login Test", email, "password123");

            GameClient client = _factory.CreateGameClient();
            HttpResponseMessage response = await client.LoginAsync(email.ToUpperInvariant(), "password123");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("Hello, Login Test", await client.Http.GetStringAsync("/"));
        }

        [Theory]
        [InlineData("wrong-password1")]
        [InlineData("")]
        public async Task Login_WithWrongPassword_ShowsAGenericError(string password)
        {
            string email = NewEmail();
            await _factory.CreateGameClient().RegisterAsync("Login Test", email, "password123");

            GameClient client = _factory.CreateGameClient();
            HttpResponseMessage response = await client.LoginAsync(email, password);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain("Hello, Login Test", await client.Http.GetStringAsync("/"));
        }

        [Fact]
        public async Task Login_UnknownEmail_AndWrongPassword_ShowTheSameMessage()
        {
            string email = NewEmail();
            await _factory.CreateGameClient().RegisterAsync("Login Test", email, "password123");

            string unknown = await (await _factory.CreateGameClient().LoginAsync(NewEmail(), "password123")).Content.ReadAsStringAsync();
            string wrong = await (await _factory.CreateGameClient().LoginAsync(email, "password999")).Content.ReadAsStringAsync();

            Assert.Contains("Invalid email or password.", unknown);
            Assert.Contains("Invalid email or password.", wrong);
        }

        [Fact]
        public async Task TheDemoPlayerAccount_CannotBeUsedToSignIn()
        {
            GameClient guest = _factory.CreateGameClient();
            await guest.MoveAsync(null, 7, 7);   // creates the demo player

            HttpResponseMessage response = await _factory.CreateGameClient().LoginAsync("demo@gomoku.local", "DemoPasswordHash");

            Assert.Contains("Invalid email or password.", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Logout_ThroughPost_SignsTheUserOut()
        {
            GameClient client = _factory.CreateGameClient();
            await client.RegisterAsync("Logout Test", NewEmail(), "password123");
            Assert.Contains("Hello, Logout Test", await client.Http.GetStringAsync("/"));

            HttpResponseMessage response = await client.PostFormAsync("/Account/Logout", "/", new());

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.DoesNotContain("Hello, Logout Test", await client.Http.GetStringAsync("/"));
        }
    }

    public class RateLimitTests : IClassFixture<LowRateLimitWebApplicationFactory>
    {
        private readonly LowRateLimitWebApplicationFactory _factory;

        public RateLimitTests(LowRateLimitWebApplicationFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task RepeatedLoginAttempts_AreRateLimited()
        {
            GameClient client = _factory.CreateGameClient();
            var statuses = new List<HttpStatusCode>();

            for (int i = 0; i < LowRateLimitWebApplicationFactory.Limit + 2; i++)
            {
                HttpResponseMessage response = await client.LoginAsync("nobody@example.com", "password123");
                statuses.Add(response.StatusCode);
            }

            Assert.All(statuses.Take(LowRateLimitWebApplicationFactory.Limit), s => Assert.Equal(HttpStatusCode.OK, s));
            Assert.All(statuses.Skip(LowRateLimitWebApplicationFactory.Limit), s => Assert.Equal(HttpStatusCode.TooManyRequests, s));

            // Pages that are not login/registration are not affected.
            HttpResponseMessage home = await client.Http.GetAsync("/");
            Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        }
    }
}
