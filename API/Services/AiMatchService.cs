using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.DTOs;
using API.Entities;
using API.Helpers;
using API.Interfaces;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace API.Services
{
    public class AiMatchService : IAiMatchService
    {
        private readonly QdrantClient _qdrantClient;
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private const string CollectionName = "ai_profiles_v2";

        public AiMatchService(QdrantClient qdrantClient, HttpClient httpClient, IConfiguration config)
        {
            _qdrantClient = qdrantClient;
            _httpClient = httpClient;
            _config = config;
        }

        public async Task UpsertProfileVectorAsync(CreateProfileVectorDto profile)
        {
            await EnsureCollectionExistsAsync();

            // 1. Give Gemini the exact data you have in your Member class
            var combinedText = $"Name: {profile.DisplayName}. Bio/Description: {profile.Description}. Location: {profile.City}, {profile.Country}.";

            // 2. Get vector from Gemini
            var vector = await GenerateEmbeddingAsync(combinedText);

            // 3. Prepare the Qdrant row
            var point = new PointStruct
            {
                // FIX: Convert the plain string ID into a valid Qdrant UUID format
                Id = new PointId { Uuid = GenerateDeterministicUuid(profile.UserId) },
                Vectors = vector,
                Payload =
            {
                // The real database ID ("lisa-id") is safely preserved in the payload!
                ["userId"] = profile.UserId,
                ["gender"] = profile.Gender,
                ["age"] = profile.Age,
                ["displayName"] = profile.DisplayName,
                ["country"] = profile.Country,
                ["city"] = profile.City,
                // Save the image URL (default to empty string if null)
                ["imageUrl"] = profile.ImageUrl ?? ""
            }
            };

            await _qdrantClient.UpsertAsync(CollectionName, new[] { point });
        }

        public async Task<PaginatedResult<Member>> GetAiMatchesAsync(MemberParams memberParams)
        {
            await EnsureCollectionExistsAsync();

            // 1. Agentic parsing: Extract hard filters from natural language
            var originalPrompt = memberParams.Prompt ?? "";
            var intent = await ParseSearchIntentAsync(originalPrompt);

            // 2. Fallbacks: Extracted filters take priority, fall back to UI filters
            var targetGender = intent.Gender ?? memberParams.Gender;
            var targetMinAge = intent.MinAge ?? memberParams.MinAge;
            var targetMaxAge = intent.MaxAge ?? memberParams.MaxAge;

            var searchPrompt = string.IsNullOrWhiteSpace(intent.SemanticPrompt) ? originalPrompt : intent.SemanticPrompt;

            // 3. Generate embeddings for the qualitative portion
            var searchVector = await GenerateEmbeddingAsync(searchPrompt);

            // 4. Build Qdrant filter conditions
            var filterConditions = new Filter();

            if (!string.IsNullOrEmpty(memberParams.CurrentMemberId))
            {
                filterConditions.MustNot.Add(Conditions.MatchKeyword("userId", memberParams.CurrentMemberId));
            }

            // Apply Agent-Extracted Gender
            if (!string.IsNullOrEmpty(targetGender))
            {
                filterConditions.Must.Add(Conditions.MatchKeyword("gender", targetGender.ToLower()));
            }

            // Apply Agent-Extracted Age
            filterConditions.Must.Add(Conditions.Range("age", new Qdrant.Client.Grpc.Range
            {
                Gte = targetMinAge,
                Lte = targetMaxAge
            }));

            ulong offset = (ulong)((memberParams.PageNumber - 1) * memberParams.PageSize);
            ulong limit = (ulong)memberParams.PageSize;

            // 5. Execute vector search with payload filters
            var searchResults = await _qdrantClient.QueryAsync(
                collectionName: CollectionName,
                query: searchVector,
                filter: filterConditions,
                limit: limit,
                offset: offset
            );

            // 6. Map Qdrant payload to Member entities
            var members = searchResults.Select(r => new Member
            {
                Id = r.Payload["userId"].StringValue,
                Gender = r.Payload["gender"].StringValue,
                DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-(int)r.Payload["age"].IntegerValue)),
                DisplayName = r.Payload.ContainsKey("displayName") ? r.Payload["displayName"].StringValue : "Unknown",
                Country = r.Payload.ContainsKey("country") ? r.Payload["country"].StringValue : "Unknown",
                City = r.Payload.ContainsKey("city") ? r.Payload["city"].StringValue : "Unknown",
                ImageUrl = r.Payload.ContainsKey("imageUrl") && !string.IsNullOrEmpty(r.Payload["imageUrl"].StringValue)
                    ? r.Payload["imageUrl"].StringValue
                    : null
            }).ToList();

            var totalCount = members.Count == memberParams.PageSize ?
                            (int)offset + members.Count + 1 :
                            (int)offset + members.Count;

            return new PaginatedResult<Member>
            {
                Metadata = new PaginationMetadata
                {
                    CurrentPage = memberParams.PageNumber,
                    PageSize = memberParams.PageSize,
                    TotalCount = totalCount,
                    TotalPages = (int)Math.Ceiling(totalCount / (double)memberParams.PageSize)
                },
                Items = members
            };
        }

        // --- Private Helper Methods ---

        private void SetPropertyIfExist(object obj, string propName, object value)
        {
            var prop = obj.GetType().GetProperty(propName);
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(obj, value);
            }
        }

        private async Task EnsureCollectionExistsAsync()
        {
            var collections = await _qdrantClient.ListCollectionsAsync();
            if (!collections.Contains(CollectionName))
            {
                await _qdrantClient.CreateCollectionAsync(
                    CollectionName,
                    // UPDATED: Set size to 3072 to match gemini-embedding-2
                    new VectorParams { Size = 3072, Distance = Distance.Cosine }
                );

                await _qdrantClient.CreatePayloadIndexAsync(CollectionName, "userId", PayloadSchemaType.Keyword);
                await _qdrantClient.CreatePayloadIndexAsync(CollectionName, "gender", PayloadSchemaType.Keyword);
                await _qdrantClient.CreatePayloadIndexAsync(CollectionName, "age", PayloadSchemaType.Integer);
            }
        }

        private async Task<float[]> GenerateEmbeddingAsync(string text)
        {
            var rawKey = _config["Gemini:ApiKey"]?.Trim() ?? "";
            if (string.IsNullOrEmpty(rawKey)) throw new Exception("Gemini API Key missing.");

            var safeKey = Uri.EscapeDataString(rawKey);

            // 1. Update the URL to the current active model: gemini-embedding-001
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-001:embedContent?key={safeKey}";

            var payload = new
            {
                model = "models/gemini-embedding-001",
                content = new { parts = new[] { new { text } } }
            };

            // 2. Add the required Auth Key headers (same as the parser method)
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("x-goog-api-client", "genai-csharp");

            var response = await _httpClient.PostAsJsonAsync(url, payload);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new HttpRequestException($"Gemini API Error: {response.StatusCode}. Details: {errorContent}");
            }

            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            return json.GetProperty("embedding").GetProperty("values")
                       .EnumerateArray().Select(x => x.GetSingle()).ToArray();
        }

        private string GenerateDeterministicUuid(string input)
        {
            using var md5 = MD5.Create();
            var hash = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
            return new Guid(hash).ToString();
        }

        private async Task<AiSearchIntent> ParseSearchIntentAsync(string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt)) return new AiSearchIntent { SemanticPrompt = prompt };

            // 1. Read, Trim, and Escape the key
            var rawKey = _config["Gemini:ApiKey"]?.Trim() ?? "";
            var safeKey = Uri.EscapeDataString(rawKey);

            // 2. Build the URL (Make sure there are NO spaces inside these quotes!)
            // Update the URL to use gemini-3.5-flash
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash:generateContent?key={safeKey}";

            // Simplified the payload to safely bypass API Schema rejections
            var payload = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new
                            {
                                text = "Extract filters from this matchmaking search prompt.\n" +
                                       "Respond ONLY with a raw JSON object. Do not include markdown backticks. " +
                                       "Keys to use: 'gender' (string: 'male', 'female', or null), 'minAge' (integer or null), 'maxAge' (integer or null), 'semanticPrompt' (string: the remaining text).\n" +
                                       $"Prompt: \"{prompt}\""
                            }
                        }
                    }
                }
            };

            try
            {
                // Clear headers and set the client identifier
                _httpClient.DefaultRequestHeaders.Clear();
                _httpClient.DefaultRequestHeaders.Add("x-goog-api-client", "genai-csharp");
                var response = await _httpClient.PostAsJsonAsync(url, payload);
                //if (!response.IsSuccessStatusCode) return new AiSearchIntent { SemanticPrompt = prompt };
                if (!response.IsSuccessStatusCode)
                {
                    // Temporarily read the exact error from Google to see why it's throwing a 404
                    var errorBody = await response.Content.ReadAsStringAsync();
                    throw new Exception($"Gemini Parser Error: {response.StatusCode}. Details: {errorBody}");
                }
                var jsonDoc = await response.Content.ReadFromJsonAsync<JsonDocument>();
                var textResponse = jsonDoc?.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text").GetString();

                if (string.IsNullOrWhiteSpace(textResponse)) return new AiSearchIntent { SemanticPrompt = prompt };

                // Strip any accidental markdown formatting the LLM might have returned
                var cleanJson = textResponse.Replace("```json", "").Replace("```", "").Trim();

                return JsonSerializer.Deserialize<AiSearchIntent>(cleanJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? new AiSearchIntent { SemanticPrompt = prompt };
            }
            catch (Exception ex)
            {
                Console.WriteLine("The error of Ai Search " + ex.Message);
                // If anything fails during JSON parsing, fallback safely to standard text search
                return new AiSearchIntent { SemanticPrompt = prompt };
            }
        }

        // Make sure you have this using statement at the top of the file:
        // using Qdrant.Client.Grpc;

        public async Task UpdateProfilePhotoAsync(string userId, string imageUrl)
        {
            // 1. Just parse your generated string into a standard C# Guid
            var pointId = Guid.Parse(GenerateDeterministicUuid(userId));

            var payloadUpdate = new Dictionary<string, Value>
            {
                ["imageUrl"] = imageUrl
            };

            // 2. Pass it directly as an array of Guids. 
            // Using positional arguments here guarantees we hit the exact right overload.
            await _qdrantClient.SetPayloadAsync(
                CollectionName,
                payloadUpdate,
                new[] { pointId }
            );
        }
    }
}
