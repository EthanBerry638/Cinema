namespace Cinema.Web.Services;

public sealed class MovieService(HttpClient httpClient)
{
    private readonly HttpClient _httpClient = httpClient;
}
