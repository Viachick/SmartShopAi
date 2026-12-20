using System.Net.Http.Json;
using System.Text.Json;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace SmartShopAi;

public class KnowledgeService(IConfiguration config, HttpClient httpClient)
{
	private readonly QdrantClient _qdrant = new("localhost", 6334);
	private readonly string _apiKey = config["GeminiApiKey"]!;
	private const string CollectionName = "smartshop_rules";

	// 1. Загружаем правила из файла store_rules.txt в Qdrant
	public async Task InitializeKnowledgeBaseAsync()
	{
		var filePath = Path.Combine(AppContext.BaseDirectory, "store_rules.txt");
		if (!File.Exists(filePath)) return;

		// Если коллекция уже создана, не дублируем данные
		var collections = await _qdrant.ListCollectionsAsync();
		if (collections.Contains(CollectionName)) return;

		// Читаем текст и режем по пустой строке на отдельные правила (чанки)
		var text = await File.ReadAllTextAsync(filePath);
		var chunks = text.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries);

		var points = new List<PointStruct>();
		ulong id = 1;

		foreach (var chunk in chunks)
		{
			var vector = await GetEmbeddingAsync(chunk.Trim());
			if (vector.Length == 0) continue;

			// При первом векторе создаем коллекцию в Qdrant нужной размерности
			if (id == 1)
			{
				await _qdrant.CreateCollectionAsync(CollectionName, new VectorParams
				{
					Size = (ulong)vector.Length,
					Distance = Distance.Cosine
				});
			}

			points.Add(new PointStruct
			{
				Id = id++,
				Vectors = vector,
				Payload = { ["text"] = chunk.Trim() }
			});
		}

		if (points.Count > 0)
		{
			await _qdrant.UpsertAsync(CollectionName, points);
		}
	}

	// 2. Ищем самый близкий по смыслу абзац под вопрос клиента
	public async Task<string> SearchRelevantRuleAsync(string question)
	{
		var collections = await _qdrant.ListCollectionsAsync();
		if (!collections.Contains(CollectionName)) return string.Empty;

		var queryVector = await GetEmbeddingAsync(question);
		if (queryVector.Length == 0) return string.Empty;

		// Берем 1-2 самых релевантных абзаца из Qdrant
		var searchResults = await _qdrant.SearchAsync(CollectionName, queryVector, limit: 2);
		var foundTexts = searchResults
			.Where(r => r.Score > 0.45f) // отсекаем совсем неподходящие по смыслу куски
			.Select(r => r.Payload["text"].StringValue);

		return string.Join("\n\n", foundTexts);
	}

	// Вспомогательный метод: превращает любой текст в вектор чисел через Google Embedding API
	private async Task<float[]> GetEmbeddingAsync(string text)
	{
		var baseUrl = "https://" + "generativelanguage" + ".googleapis.com";
		var path = "/v1beta/models/gemini-embedding-001:embedContent?key=";
		var url = baseUrl + path + _apiKey;

		var requestBody = new
		{
			model = "models/gemini-embedding-001",
			content = new { parts = new[] { new { text } } }
		};

		var response = await httpClient.PostAsJsonAsync(url, requestBody);
		if (!response.IsSuccessStatusCode) return [];

		using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
		return doc.RootElement
			.GetProperty("embedding")
			.GetProperty("values")
			.EnumerateArray()
			.Select(v => v.GetSingle())
			.ToArray();
	}

}
