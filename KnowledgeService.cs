using System.Net.Http.Json;
using System.Text.Json;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using UglyToad.PdfPig;
using static Qdrant.Client.Grpc.Conditions;

namespace SmartShopAi;

public class KnowledgeService(IConfiguration config, HttpClient httpClient)
{
	private readonly QdrantClient _qdrant = new(config["Qdrant:Host"] ?? "localhost", 6334);
	private readonly string _apiKey = config["GeminiApiKey"]!;
	private const string CollectionName = "smartshop_rules";

	// 1. Первичная загрузка .txt и .pdf из папки приложения
	public async Task InitializeKnowledgeBaseAsync()
	{
		var collections = await _qdrant.ListCollectionsAsync();
		if (collections.Contains(CollectionName)) return;

		var baseDir = AppContext.BaseDirectory;

		// Загружаем store_rules.txt, если есть
		var txtPath = Path.Combine(baseDir, "store_rules.txt");
		if (File.Exists(txtPath))
		{
			var text = await File.ReadAllTextAsync(txtPath);
			await IndexChunksAsync(SplitTextWithOverlap(text, 500, 80), "store_rules.txt", pageNumber: 1);
		}

		// Загружаем все .pdf файлы из папки Docs, если она создана
		var docsDir = Path.Combine(baseDir, "Docs");
		if (Directory.Exists(docsDir))
		{
			foreach (var pdfFile in Directory.GetFiles(docsDir, "*.pdf"))
			{
				using var stream = File.OpenRead(pdfFile);
				await IngestPdfStreamAsync(stream, Path.GetFileName(pdfFile));
			}
		}
	}

	// 2. Индексация PDF-потока (работает и при старте, и при загрузке нового PDF на лету)
	public async Task<int> IngestPdfStreamAsync(Stream pdfStream, string fileName)
	{
		var collections = await _qdrant.ListCollectionsAsync();
		if (collections.Contains(CollectionName))
		{
			await _qdrant.DeleteAsync(CollectionName, MatchKeyword("source", fileName));
		}

		using var pdf = PdfDocument.Open(pdfStream);
		int totalChunks = 0;

		foreach (var page in pdf.GetPages())
		{
			var cleanText = page.Text.Replace("\r\n", " ").Replace("\n", " ");
			var chunks = SplitTextWithOverlap(cleanText, chunkSize: 600, overlap: 100);
			totalChunks += await IndexChunksAsync(chunks, fileName, page.Number);
		}

		return totalChunks;
	}

	// 3. Актуальный поиск через QueryAsync с возвратом источника и страницы
	public async Task<string> SearchRelevantRuleAsync(string question)
	{
		var collections = await _qdrant.ListCollectionsAsync();
		if (!collections.Contains(CollectionName)) return string.Empty;

		var queryVector = await GetEmbeddingAsync(question);
		if (queryVector.Length == 0) return string.Empty;

		var searchResults = await _qdrant.QueryAsync(
			collectionName: CollectionName,
			query: queryVector,
			limit: 2
		);

		var foundTexts = searchResults
			.Where(r => r.Score > 0.45f)
			.Select(r =>
			{
				var source = r.Payload.TryGetValue("source", out var s) ? s.StringValue : "Документ";
				var page = r.Payload.TryGetValue("page", out var p) ? p.IntegerValue : 1;
				return $"[Источник: {source}, стр. {page}]\n{r.Payload["text"].StringValue}";
			});

		return string.Join("\n\n", foundTexts);
	}

	private async Task<int> IndexChunksAsync(List<string> chunks, string source, int pageNumber)
	{
		var points = new List<PointStruct>();

		foreach (var chunk in chunks)
		{
			var vector = await GetEmbeddingAsync(chunk);
			if (vector.Length == 0) continue;

			var collections = await _qdrant.ListCollectionsAsync();
			if (!collections.Contains(CollectionName))
			{
				await _qdrant.CreateCollectionAsync(CollectionName, new VectorParams
				{
					Size = (ulong)vector.Length,
					Distance = Distance.Cosine
				});
			}

			points.Add(new PointStruct
			{
				Id = new PointId { Uuid = Guid.NewGuid().ToString() },
				Vectors = vector,
				Payload =
				{
					["text"] = chunk,
					["source"] = source,
					["page"] = pageNumber
				}
			});
		}

		if (points.Count > 0)
			await _qdrant.UpsertAsync(CollectionName, points);

		return points.Count;
	}

	private static List<string> SplitTextWithOverlap(string text, int chunkSize, int overlap)
	{
		var chunks = new List<string>();
		int start = 0;

		while (start < text.Length)
		{
			int length = Math.Min(chunkSize, text.Length - start);
			string chunk = text.Substring(start, length).Trim();
			if (!string.IsNullOrWhiteSpace(chunk))
				chunks.Add(chunk);

			if (start + length >= text.Length) break;
			start += (chunkSize - overlap);
		}

		return chunks;
	}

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
