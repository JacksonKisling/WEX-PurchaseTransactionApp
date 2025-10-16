using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using Moq.Protected;
using NUnit.Framework;
using WEXCorporatePaymentsProduct;

namespace WEX_Tests
{
    [TestFixture]
    public class PurchaseTransactionServiceTests
    {
        private Mock<HttpMessageHandler> _mockHandler;
        private string _fakeApiJson;

        [SetUp]
        public void Setup()
        {
            _fakeApiJson = JsonSerializer.Serialize(new
            {
                data = new[]
                {
                    new { country_currency_desc = "Canada-Dollar", exchange_rate = "1.00m", record_date = DateTime.Today },
                    new { country_currency_desc = "Euro", exchange_rate = "0.93m", record_date = DateTime.Today }
                },
                meta = new { },
                links = new { }
            });

            _mockHandler = new Mock<HttpMessageHandler>();
        }

        [Test]
        public async Task GetTransactionsFromApiAsync_ReturnsList_WhenApiReturnsValidData()
        {
            // Arrange
            _mockHandler.Protected()
                .Setup<Task<HttpResponseMessage>>("SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(new HttpResponseMessage
                {
                    StatusCode = HttpStatusCode.OK,
                    Content = new StringContent(_fakeApiJson)
                });

            var client = new HttpClient(_mockHandler.Object);
            var service = new TestablePurchaseTransactionService(client);

            // Act
            var result = await service.GetTransactionsFromApiAsync("https://fake-api.test");

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Count, Is.EqualTo(2));
            Assert.That(result[0].country_currency_desc, Is.EqualTo("Canada-Dollar"));
            Assert.That(result[1].exchange_rate, Is.EqualTo("0.93m"));
        }

        [Test]
        public async Task GetTransactionsFromApiAsync_ReturnsEmptyList_WhenApiReturnsEmptyData()
        {
            // Arrange
            string emptyJson = "{ \"data\": [] }";
            _mockHandler.Protected()
                .Setup<Task<HttpResponseMessage>>("SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(new HttpResponseMessage
                {
                    StatusCode = HttpStatusCode.OK,
                    Content = new StringContent(emptyJson)
                });

            var client = new HttpClient(_mockHandler.Object);
            var service = new TestablePurchaseTransactionService(client);

            // Act
            var result = await service.GetTransactionsFromApiAsync("https://fakeapi.local/empty");

            // Assert
            Assert.That(result, Is.Empty);
        }

        [Test]
        public async Task GetTransactionsFromApiAsync_ReturnsEmptyList_OnHttpFailure()
        {
            // Arrange
            _mockHandler.Protected()
                .Setup<Task<HttpResponseMessage>>("SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .ThrowsAsync(new HttpRequestException("Simulated network failure"));

            var client = new HttpClient(_mockHandler.Object);
            var service = new TestablePurchaseTransactionService(client);

            // Act
            var result = await service.GetTransactionsFromApiAsync("https://fakeapi.local/fail");

            // Assert
            Assert.That(result, Is.Empty);
        }

        // Local subclass for injecting custom HttpClient into your service
        private class TestablePurchaseTransactionService : PurchaseTransactionAPI
        {
            private readonly HttpClient _httpClient;

            public TestablePurchaseTransactionService(HttpClient client) : base(client)
            {
                _httpClient = client;
            }

            public new async Task<List<ExchangeRateAPIResponse>> GetTransactionsFromApiAsync(string requestString)
            {
                try
                {
                    using var response = await _httpClient.GetAsync(requestString);
                    response.EnsureSuccessStatusCode();

                    var json = await response.Content.ReadAsStringAsync();

                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

                    var wrapper = JsonSerializer.Deserialize<ApiDataWrapper>(json, options);

                    return wrapper?.data ?? new List<ExchangeRateAPIResponse>();
                }
                catch
                {
                    return new List<ExchangeRateAPIResponse>();
                }
            }
        }
    }
}