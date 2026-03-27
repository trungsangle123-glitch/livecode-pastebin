using System.Net.Http.Json;
using System.Text.Json;
using ConsoleApp1;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace NobelLaureatesPastebin;

class Program
{
    private static NobelData? nobelData;
    private static string? apiDevKey;
    private static string? lastPasteKey;

    // Data models
    public class NobelData
    {
        public List<Prize> prizes { get; set; } = new();
    }

    static async Task Main(string[] args)
    {
        Console.WriteLine("=== Nobel Laureates Console App with Menu (.NET 8) ===\n");

        // Load JSON data
        string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data.json");
        if (!File.Exists(jsonPath))
        {
            Console.WriteLine("ERROR: data.json not found in the application folder!");
            Console.ReadKey();
            return;
        }

        string jsonContent = await File.ReadAllTextAsync(jsonPath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        nobelData = JsonSerializer.Deserialize<NobelData>(jsonContent, options);

        if (nobelData == null)
        {
            Console.WriteLine("ERROR: Failed to load Nobel data.");
            return;
        }

        // Get Pastebin API key
        Console.Write("Enter your Pastebin API Dev Key (or press Enter to skip): ");
        apiDevKey = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(apiDevKey)) apiDevKey = null;

        Console.WriteLine($"Pastebin features: {(apiDevKey != null ? "ENABLED" : "DISABLED")}\n");

        // Setup Host with HttpClientFactory
        var host = Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                services.AddHttpClient("Pastebin", client =>
                {
                    client.BaseAddress = new Uri("https://pastebin.com/");
                    client.DefaultRequestHeaders.Add("User-Agent", "NobelLaureatesApp/1.0");
                });
            })
            .Build();

        var httpClientFactory = host.Services.GetRequiredService<IHttpClientFactory>();

        // Main menu loop
        while (true)
        {
            Console.Clear();
            Console.WriteLine("╔════════════════════════════════════════════╗");
            Console.WriteLine("║         NOBEL LAUREATES MENU              ║");
            Console.WriteLine("╟────────────────────────────────────────────╢");
            Console.WriteLine("║ 1. Medicine laureates before 1980         ║");
            Console.WriteLine("║ 2. Custom laureates report                ║");
            if (lastPasteKey != null)
                Console.WriteLine("║ 3. Delete last created Pastebin           ║");
            Console.WriteLine("║ 0. Exit                                   ║");
            Console.WriteLine("╚════════════════════════════════════════════╝");

            Console.Write("\nChoose an option (0-3): ");
            string? choice = Console.ReadLine()?.Trim();

            switch (choice)
            {
                case "1":
                    var lines1 = GenerateAndPrintLaureates("medicine", 1980);
                    string content1 = string.Join(Environment.NewLine, lines1);
                    await HandlePastebinFlow(httpClientFactory, content1, "Nobel Medicine Laureates Before 1980");
                    break;

                case "2":
                    Console.Write("Enter category (medicine/physics/chemistry/literature/peace/economics): ");
                    string category = Console.ReadLine()?.Trim().ToLower() ?? "";

                    Console.Write("Enter max year (before this year) or 0 for ALL: ");
                    int.TryParse(Console.ReadLine()?.Trim(), out int maxYear);

                    var lines2 = GenerateAndPrintLaureates(category, maxYear);
                    string content2 = string.Join(Environment.NewLine, lines2);

                    string title = maxYear > 0
                        ? $"Nobel {category.ToUpper()} Laureates Before {maxYear}"
                        : $"Nobel {category.ToUpper()} Laureates (All years)";

                    await HandlePastebinFlow(httpClientFactory, content2, title);
                    break;

                case "3":
                    if (lastPasteKey != null && apiDevKey != null)
                    {
                        Console.WriteLine($"Deleting paste: {lastPasteKey}...");
                        bool deleted = await DeletePastebinAsync(httpClientFactory, apiDevKey, lastPasteKey);
                        if (deleted)
                        {
                            Console.WriteLine("Paste deleted successfully.");
                            lastPasteKey = null;
                        }
                        else
                        {
                            Console.WriteLine("Failed to delete paste.");
                        }
                    }
                    else
                    {
                        Console.WriteLine("No paste to delete or Pastebin disabled.");
                    }
                    break;

                case "0":
                    Console.WriteLine("Goodbye!");
                    return;

                default:
                    Console.WriteLine("Invalid option. Please try again.");
                    break;
            }

            Console.WriteLine("\nPress any key to return to menu...");
            Console.ReadKey();
        }
    }

    static List<string> GenerateAndPrintLaureates(string targetCategory, int beforeYear)
    {
        var report = new List<string>
        {
            $"Nobel Prize in {targetCategory.ToUpper()}",
            beforeYear > 0 ? $"Laureates Before {beforeYear}" : "Laureates (All years)",
            "==============================================",
            $"Generated on: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
            ""
        };

        bool foundAny = false;

        foreach (var prize in nobelData?.prizes ?? new List<Prize>())
        {
            if (!string.IsNullOrEmpty(targetCategory) &&
                !prize.category?.Equals(targetCategory, StringComparison.OrdinalIgnoreCase) == true)
                continue;

            if (beforeYear > 0)
            {
                if (!int.TryParse(prize.year, out int prizeYear) || prizeYear >= beforeYear)
                    continue;
            }

            if (prize.laureates?.Count > 0)
            {
                foreach (var laureate in prize.laureates)
                {
                    string fullName = $"{laureate.firstname} {laureate.surname}".Trim();
                    string motivation = laureate.motivation ?? "No motivation provided";
                    string line = $"• {prize.year} | {fullName} | {motivation}";
                    report.Add(line);
                    Console.WriteLine(line);
                    foundAny = true;
                }
            }
            else if (!string.IsNullOrEmpty(prize.overallMotivation))
            {
                string line = $"• {prize.year} | NO PRIZE AWARDED | {prize.overallMotivation}";
                report.Add(line);
                Console.WriteLine(line);
                foundAny = true;
            }
        }

        if (!foundAny)
        {
            string noResults = "No matching laureates found.";
            report.Add(noResults);
            Console.WriteLine(noResults);
        }

        report.Add("");
        report.Add($"Total entries: {report.Count - 5}");

        return report;
    }

    static async Task HandlePastebinFlow(IHttpClientFactory clientFactory, string reportContent, string title)
    {
        if (apiDevKey == null)
        {
            Console.WriteLine("Pastebin features are disabled.");
            return;
        }

        Console.Write("\nCreate Pastebin with this report? (y/n): ");
        string answer = Console.ReadLine()?.Trim().ToLower() ?? "";
        if (answer != "y" && answer != "yes") return;

        string? url = await CreatePastebinAsync(clientFactory, reportContent, apiDevKey, title);

        if (!string.IsNullOrEmpty(url))
        {
            Console.WriteLine($"\nPaste created successfully!");
            Console.WriteLine($"URL: {url}");

            // Extract paste key
            lastPasteKey = url.Split('/').LastOrDefault();

            Console.Write("Delete this paste now? (y/n): ");
            string delAnswer = Console.ReadLine()?.Trim().ToLower() ?? "";

            if (delAnswer == "y" || delAnswer == "yes")
            {
                bool deleted = await DeletePastebinAsync(clientFactory, apiDevKey, lastPasteKey!);
                if (deleted)
                {
                    Console.WriteLine("Paste deleted.");
                    lastPasteKey = null;
                }
                else
                {
                    Console.WriteLine("Delete failed.");
                }
            }
        }
    }

    // Modern Create Pastebin with proper HttpClient
    static async Task<string?> CreatePastebinAsync(IHttpClientFactory clientFactory, string content, string apiKey, string title)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            Console.WriteLine("Error: Content is empty.");
            return null;
        }

        // Truncate if too large (Pastebin free limit is roughly 512 KB)
        if (content.Length > 400_000)
        {
            content = content.Substring(0, 400_000) + "\n\n... (truncated due to size limit)";
            Console.WriteLine("Warning: Content was too large and has been truncated.");
        }

        const int MAX_RETRIES = 4;
        const int DELAY_MS = 3000;   // Increased delay

        for (int attempt = 1; attempt <= MAX_RETRIES; attempt++)
        {
            try
            {
                Console.WriteLine($"Uploading to Pastebin... (Attempt {attempt}/{MAX_RETRIES})");

                var client = clientFactory.CreateClient("Pastebin");

                // Important: Force TLS 1.2 + 1.3 and disable HTTP/2 for better compatibility with Pastebin
                var handler = new HttpClientHandler
                {
                    SslProtocols = System.Security.Authentication.SslProtocols.Tls12 |
                                   System.Security.Authentication.SslProtocols.Tls13,
                    AutomaticDecompression = System.Net.DecompressionMethods.All
                };

                // Use a dedicated client for this call to avoid shared client issues
                using var tempClient = new HttpClient(handler)
                {
                    BaseAddress = new Uri("https://pastebin.com/"),
                    Timeout = TimeSpan.FromSeconds(45)
                };

                tempClient.DefaultRequestHeaders.Add("User-Agent", "NobelLaureatesApp/1.0");

                var postData = new Dictionary<string, string>
            {
                { "api_dev_key", apiKey },
                { "api_option", "paste" },
                { "api_paste_code", content },
                { "api_paste_name", title },
                { "api_paste_private", "1" },      // 1 = unlisted
                { "api_paste_expire_date", "N" }   // Never expire
            };

                using var formContent = new FormUrlEncodedContent(postData);

                var response = await tempClient.PostAsync("api/api_post.php", formContent);

                var responseBody = (await response.Content.ReadAsStringAsync()).Trim();

                if (response.IsSuccessStatusCode && responseBody.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("Pastebin created successfully!");
                    return responseBody;
                }

                // Common Pastebin error responses
                if (responseBody.Contains("Bad API request", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"Pastebin API error: {responseBody}");
                    Console.WriteLine("→ Check if your API Dev Key is correct and still valid.");
                    return null;
                }

                if (responseBody.Contains("limit", StringComparison.OrdinalIgnoreCase) ||
                    responseBody.Contains("flood", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("Rate limit / flood protection triggered by Pastebin.");
                }

                Console.WriteLine($"Unexpected response: {responseBody}");
                return null;
            }
            catch (HttpRequestException httpEx) when (httpEx.InnerException is System.Net.Sockets.SocketException)
            {
                Console.WriteLine($"Connection forcibly closed (Attempt {attempt}): {httpEx.Message}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error on attempt {attempt}: {ex.Message}");
            }

            if (attempt < MAX_RETRIES)
            {
                Console.WriteLine($"Waiting {DELAY_MS / 1000} seconds before retry...");
                await Task.Delay(DELAY_MS);
            }
        }

        Console.WriteLine("Failed to create paste after multiple attempts.");
        return null;
    }

    static async Task<bool> DeletePastebinAsync(IHttpClientFactory clientFactory, string apiKey, string pasteKey)
    {
        try
        {
            var client = clientFactory.CreateClient("Pastebin");

            var postData = new Dictionary<string, string>
            {
                { "api_dev_key", apiKey },
                { "api_option", "delete" },
                { "api_paste_key", pasteKey }
            };

            var response = await client.PostAsync("api/api_post.php", new FormUrlEncodedContent(postData));
            string responseBody = await response.Content.ReadAsStringAsync();

            return response.IsSuccessStatusCode && responseBody.Contains("Paste Removed", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Delete error: {ex.Message}");
            return false;
        }
    }
}