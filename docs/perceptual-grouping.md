# Duplicates and Slightly Modified Copies

pHash search processes indexed images in a gallery or folder, including subfolders.
Start with a maximum distance of 6; there is no need to specify a group count.
Results include groups of similar copies and images without an assigned group.

A local 64-bit **pHash** is used: EXIF orientation → first frame → RGB with transparency
composited on white → 32×32 → luminance → low-frequency DCT coefficients → comparison with the median.
Hamming distance is the number of differing bits, from 0 to 64. A lower threshold is stricter;
higher values produce more false matches. The default is set by
`PerceptualGrouping.MaxDistance`.

The algorithm is designed for resizing, JPEG recompression, and minor edits. Heavy cropping,
rotation, and substantial changes may not match. The hash describes luminance structure:
different colors and solid-color images may have identical hashes.
**Even a distance of 0 does not prove that files are byte-for-byte identical.** These are candidates for manual review,
not a deletion command; the application does not move or delete anything or change attributes.

Every pair within a group must meet the selected threshold. A "similarity chain"
does not join distant copies through an intermediate image. Groups do not overlap and are built
deterministically in path order; when similar sets overlap ambiguously, some
matching pairs may end up in different groups. A BK-tree finds candidates without an N×N matrix,
and identical hashes are placed in buckets. Worst-case runtime is still quadratic.

Hashes are cached in the SQLite `PerceptualImageHashes` table by file ID, algorithm version,
size, and modification time. Changing the threshold does not require rereading images.
Forced hash recalculation is available. Stopping preserves the completed cache
but does not publish unfinished groups. Removing files from the index also removes their hashes.
The same extensions as [CLIP](clip-grouping.md) are supported; models, LLMs, and Qdrant are not required.
Groups are reset on navigation and search clearing, just like CLIP results.
