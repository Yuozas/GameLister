namespace GameLister.Sources.Epic;

/// <summary>
/// Every Epic URL and credential, in one place.
/// </summary>
/// <remarks>
/// These are the Epic Games Launcher's own public client credentials — the same ones the
/// open-source Legendary client uses. None of this is documented or supported by Epic,
/// and it changes without notice. When it breaks, this file is the single address to fix.
/// </remarks>
public static class EpicEndpoints
{
    public const string LauncherClientId = "34a02cf8f4414e29b15921876da36f9a";

    public const string LauncherClientSecret = "daafbccc737745039dffe53d94fc76cf";

    public const string TokenUrl =
        "https://account-public-service-prod03.ol.epicgames.com/account/api/oauth/token";

    public const string LibraryItemsUrl =
        "https://library-service.live.use1a.on.epicgames.com/library/api/public/items";

    public const string CatalogBulkUrl =
        "https://catalog-public-service-prod06.ol.epicgames.com/catalog/api/shared/bulk/items";

    /// <summary>
    /// Visiting this while signed in returns JSON containing a single-use
    /// <c>authorizationCode</c>, which is what the user pastes back into the app.
    /// </summary>
    public const string RedirectUrl =
        $"https://www.epicgames.com/id/api/redirect?clientId={LauncherClientId}&responseType=code";
}
