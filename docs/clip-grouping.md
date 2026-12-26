# Automatic Image Grouping

1. Run `Install-Models.ps1` and select **CLIP** installation (you can skip the other steps).
   This downloads the `Xenova/clip-vit-base-patch32` vision encoder, FP32, approximately 335 MB.
2. Start CLIP grouping for a gallery or folder: indexed images are processed,
   including subfolders. The group count is determined automatically by default.

The model runs locally on the CPU, without LLMs, Qdrant, or sending images over the network.
Grouping uses cosine similarity between embeddings. In automatic mode, **HDBSCAN**
identifies stable clusters of similar images and determines the group count itself.
Images without a stable group remain ungrouped; this is not a processing error.
If there are no stable groups, all images may remain ungrouped.
The minimum group size is configurable (default: 5 images);
a smaller value allows smaller groups to be found. There is no need to tune the group count.
If there are fewer images than the minimum size, they remain ungrouped.
A sufficiently large collection of identical embeddings is treated as one group.
Automatic mode can be disabled to specify a group count for the previous **spherical k-means** algorithm
(default: 10; identical images may produce fewer groups).
Thematic group names are not generated automatically yet.

HDBSCAN calculates pairwise distances as needed, without caching a distance matrix.
Runtime grows roughly quadratically with the number of images; the cluster tree can also
require substantial memory for large collections. Start with a single
folder rather than an entire gallery. Feature similarity does not guarantee alignment with human-defined themes.

Groups are temporary: selecting another folder, clearing search, or starting a new search resets them.
Files and attributes are not changed. Embeddings are stored in the `ClipEmbeddings` table
of the portable SQLite database; changing the grouping mode or parameters does not require rerunning inference.
The cache is validated against the ONNX model's SHA-256, image preprocessing version, file size,
and modification time. A forced cache recalculation is available.
Removing files from the index also removes their CLIP cache.

Supported formats: `.jpg .jpeg .png .bmp .gif .tif .tiff .webp`; animations use
the first frame. Videos and other formats are skipped. Errors reading individual images
are included in the report; stopping preserves embeddings already calculated for the next run.
Default parameters in the `ClipGrouping` section of `appsettings.json`:
`ModelPath`, `Automatic` (true), `MinimumGroupSize` (5), `GroupCount` (10, fixed mode only).
Older files without `Automatic` also enable automatic mode.
Custom ONNX exports must match CLIP ViT-B/32: RGB 224×224,
`pixel_values` input, and a projected `image_embeds` output with 512 dimensions.
