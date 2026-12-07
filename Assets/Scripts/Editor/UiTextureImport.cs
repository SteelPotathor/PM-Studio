using UnityEditor;

/// <summary>
/// Réglages d'import des images d'interface (Assets/Art/UI) : sans répétition, à leur taille d'origine,
/// et avec mipmaps. Une image ajoutée plus tard dans ce dossier les reçoit aussi.
/// </summary>
public class UiTextureImport : AssetPostprocessor
{
    public const string Folder = "Assets/Art/UI/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;

        var importer = (TextureImporter)assetImporter;
        // « Editor GUI and Legacy GUI » : le type prévu pour les images dessinées par OnGUI.
        importer.textureType = TextureImporterType.GUI;
        // Les images s'affichent bien plus petites que leur taille d'origine (le logo de 512 px
        // tient dans une cinquantaine de pixels) : sans mipmaps, la réduction les crénelle.
        // Le filtre Kaiser garde les réductions plus nettes que le filtre par défaut.
        importer.mipmapEnabled = true;
        importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        importer.filterMode = UnityEngine.FilterMode.Trilinear;
        importer.alphaIsTransparency = true;
        // Le fond d'écran fait 2560 px : la limite par défaut (2048) le réduirait.
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
