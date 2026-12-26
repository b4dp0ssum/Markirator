using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Markirator.Core.Inference.WD14Models;

internal class WD14ImageTagger : IWD14ImageTagger
{
    private readonly ILogger<WD14ImageTagger> _logger;
    private InferenceSession? _session;
    private string[]? _tags;
    private readonly SessionOptions _sessionOptions;
    private bool _isDisposed;
    private string _inputName = "input";
    private string _outputName = "output";
    private int _inputChannels = 3;
    private int _inputHeight = 448;
    private int _inputWidth = 448;
    private bool _isNHWC = false; // true = NHWC format, false = NCHW format

    // CTOR
    public WD14ImageTagger(ILogger<WD14ImageTagger> logger)
    {
        _logger = logger;
        _sessionOptions = new SessionOptions();
        // Use the CPU for execution (can be configured for a GPU if available)
        _sessionOptions.AppendExecutionProvider_CPU(0);
    }

    public bool IsModelLoaded => _session != null && _tags != null;

    public async Task LoadModelAsync(string modelPath, string tagsPath)
    {
        if (!File.Exists(modelPath))
            throw new FileNotFoundException($"Model file not found: {modelPath}");

        if (!File.Exists(tagsPath))
            throw new FileNotFoundException($"Tags file not found: {tagsPath}");

        // Load the ONNX model.
        // The tagger is a singleton, so dispose the previous session; otherwise, each model
        // change leaves another one in memory (eva02-large uses hundreds of MB).
        // Dispose the old session only after the new one loads successfully: if construction fails,
        // the tagger remains functional with the previous model.
        var session = await Task.Run(() => new InferenceSession(modelPath, _sessionOptions));
        _session?.Dispose();
        _session = session;

        // Get input and output node names from model metadata
        var inputMetadata = _session.InputMetadata;
        var outputMetadata = _session.OutputMetadata;

        if (inputMetadata.Count > 0)
        {
            _inputName = inputMetadata.Keys.First();
            var inputInfo = inputMetadata[_inputName];

            // Get input dimensions
            // For NCHW: [batch, channels, height, width]
            // For NHWC: [batch, height, width, channels]
            if (inputInfo.Dimensions != null && inputInfo.Dimensions.Length >= 4)
            {
                var dims = inputInfo.Dimensions;

                // Determine the format from the channel dimension
                // If dims[1] = 3, this is NCHW (channels at position 1)
                // If dims[3] = 3, this is NHWC (channels at position 3)
                if (dims.Length == 4)
                {
                    if (dims[3] == 3 || dims[3] == 4)
                    {
                        // NHWC format
                        _isNHWC = true;
                        _inputHeight = dims[1] > 0 ? dims[1] : 448;
                        _inputWidth = dims[2] > 0 ? dims[2] : 448;
                        _inputChannels = dims[3] > 0 ? dims[3] : 3;
                    }
                    else if (dims[1] == 3 || dims[1] == 4)
                    {
                        // NCHW format
                        _isNHWC = false;
                        _inputChannels = dims[1] > 0 ? dims[1] : 3;
                        _inputHeight = dims[2] > 0 ? dims[2] : 448;
                        _inputWidth = dims[3] > 0 ? dims[3] : 448;
                    }
                    else
                    {
                        // Default to NCHW
                        _isNHWC = false;
                        _inputChannels = 3;
                        _inputHeight = dims[2] > 0 ? dims[2] : 448;
                        _inputWidth = dims[3] > 0 ? dims[3] : 448;
                    }
                }
            }
        }

        if (outputMetadata.Count > 0)
            _outputName = outputMetadata.Keys.First();

        // Load tags
        _tags = await LoadTagsAsync(tagsPath);

        // Check that the tag count matches the model output count
        if (outputMetadata.Count > 0)
        {
            var outputInfo = outputMetadata[_outputName];
            if (outputInfo.Dimensions != null && outputInfo.Dimensions.Length >= 2)
            {
                // Model output usually has shape [batch, num_tags]
                var numOutputs = outputInfo.Dimensions[outputInfo.Dimensions.Length - 1];

                // Allow a small mismatch (some tags may have been filtered out)
                if (numOutputs > 0 && Math.Abs(numOutputs - _tags.Length) > 10)
                {
                    throw new InvalidOperationException(
                        $"Tag count ({_tags.Length}) does not match the model output count ({numOutputs}). " +
                        $"Make sure you are using the correct tags file for this model.");
                }
            }
        }

        // Output debugging information
        System.Diagnostics.Debug.WriteLine($"Model loaded: {_tags.Length} tag(s), input: {_inputName}, output: {_outputName}, layout: {(_isNHWC ? "NHWC" : "NCHW")}");
        if (_tags.Length > 0)
        {
            System.Diagnostics.Debug.WriteLine($"First 10 tags: {string.Join(", ", _tags.Take(10))}");
        }
    }

    public async Task<Dictionary<string, List<ImageTagResult>>> GenerateTags(
        string[] imageFilePathArr,
        float threshold = 0.35f,
        int topK = 20,
        IProgress<float>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (_session == null || _tags == null)
            throw new InvalidOperationException("Model is not loaded. Call LoadModelAsync first.");

        var results = new Dictionary<string, List<ImageTagResult>>();

        var totalFiles = imageFilePathArr.Length;
        var processedFiles = 0;

        foreach (var imageFilePath in imageFilePathArr)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var tags = await GenerateTags(imageFilePath, threshold, topK);
                results[imageFilePath] = tags;
            }
            catch (Exception ex)
            {
                // A single file failure must not abort the entire batch, but must be logged:
                // otherwise, a corrupt file silently becomes "no tags"
                _logger.LogError(ex, "WD14 tagging failed for file {FilePath}", imageFilePath);
                results[imageFilePath] = new List<ImageTagResult>();
            }

            processedFiles++;
            var progressValue = (float)processedFiles / totalFiles * 100;
            progress?.Report(progressValue);
        }

        return results;
    }

    public async Task<List<ImageTagResult>> GenerateTags(string imagePath, float threshold = 0.35f, int topK = 20)
    {
        if (_session == null || _tags == null)
            throw new InvalidOperationException("Model is not loaded. Call LoadModelAsync first.");

        if (!File.Exists(imagePath))
            throw new FileNotFoundException($"Image not found: {imagePath}");

        return await Task.Run(() =>
        {
            using var image = Image.Load<Rgba32>(imagePath);

            // Prepare the image as in the WD14 reference implementation
            // (https://huggingface.co/spaces/SmilingWolf/wd-tagger):
            // Composite transparent pixels over white, pad the image to a square
            // while preserving its aspect ratio, then resize it to the model input.
            // A simple Resize would stretch wide frames and distort object proportions.
            // AutoOrient must precede Resize: otherwise, EXIF rotation is applied to an already resized
            // image, swapping dimensions for non-square inputs.
            using var resized = image.Clone(ctx => ctx
                .AutoOrient()
                .BackgroundColor(Color.White)
                .Resize(new ResizeOptions
                {
                    Size = new Size(_inputWidth, _inputHeight),
                    Mode = ResizeMode.Pad,
                    Position = AnchorPositionMode.Center,
                    PadColor = Color.White,
                    Sampler = KnownResamplers.Bicubic
                }));

            // Debugging: save the resized image for inspection
            // resized.Save("debug_resized.png");
            // Console.WriteLine($"Debug: saved image debug_resized.png");

            // Convert to a tensor according to the model format
            DenseTensor<float> tensor;

            // For WD14 v3 models (wd-eva02, wd-vit): BGR format, values in the 0-255 range (no division!)
            // See https://huggingface.co/spaces/SmilingWolf/wd-tagger
            if (_isNHWC)
            {
                // NHWC format: [batch, height, width, channels]
                tensor = new DenseTensor<float>(new[] { 1, _inputHeight, _inputWidth, _inputChannels });

                for (int y = 0; y < _inputHeight; y++)
                {
                    for (int x = 0; x < _inputWidth; x++)
                    {
                        var pixel = resized[x, y];
                        // BGR channel order, values 0-255
                        tensor[0, y, x, 0] = pixel.B;
                        tensor[0, y, x, 1] = pixel.G;
                        tensor[0, y, x, 2] = pixel.R;
                    }
                }
            }
            else
            {
                // NCHW format: [batch, channels, height, width]
                tensor = new DenseTensor<float>(new[] { 1, _inputChannels, _inputHeight, _inputWidth });

                for (int y = 0; y < _inputHeight; y++)
                {
                    for (int x = 0; x < _inputWidth; x++)
                    {
                        var pixel = resized[x, y];
                        // BGR channel order, values 0-255
                        tensor[0, 0, y, x] = pixel.B;
                        tensor[0, 1, y, x] = pixel.G;
                        tensor[0, 2, y, x] = pixel.R;
                    }
                }
            }

            // Run inference
            var inputs = new List<NamedOnnxValue> { NamedOnnxValue.CreateFromTensor(_inputName, tensor) };
            using var results = _session.Run(inputs);

            // Get results
            var output = results.First(r => r.Name == _outputName).AsTensor<float>();

            // WD14 v3 models already return probabilities (sigmoid is applied inside the model)
            // Do not apply sigmoid again
            var probabilities = output.ToArray();

            // Use the minimum of the tag count and output count
            var numTagsToUse = Math.Min(_tags.Length, probabilities.Length);

            // Map tags to probabilities
            var tagResults = new List<ImageTagResult>();
            for (int i = 0; i < numTagsToUse; i++)
            {
                if (probabilities[i] >= threshold)
                {
                    tagResults.Add(new ImageTagResult
                    {
                        Tag = _tags[i],
                        Confidence = probabilities[i]
                    });
                }
            }

            // Sort by confidence and take topK
            return tagResults
                .OrderByDescending(t => t.Confidence)
                .Take(topK)
                .ToList();
        });
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _session?.Dispose();
            _isDisposed = true;
        }
    }

    private async Task<string[]> LoadTagsAsync(string tagsPath)
    {
        var content = await File.ReadAllTextAsync(tagsPath);
        var lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        var tagList = new List<(int Id, string Name)>();
        bool headerSkipped = false;

        foreach (var line in lines)
        {
            var parts = line.Split(',');
            if (parts.Length < 2)
                continue;

            // Skip the header
            if (!headerSkipped)
            {
                if (line.Contains("tag_id") || line.Contains("name") || line.Contains("idx"))
                {
                    headerSkipped = true;
                    continue;
                }
                headerSkipped = true;
            }

            // Format: tag_id,name,category,count (selected_tags.csv)
            // Or: idx,name (tags.csv)
            // Or: name (tags.txt)
            if (parts.Length >= 4 && int.TryParse(parts[0].Trim(), out var tagId))
            {
                // selected_tags.csv: tag_id,name,category,count
                var tagName = parts[1].Trim().Trim('"');

                // Include ALL tags (including general/sensitive/questionable/explicit categories)
                // so the tag count matches the model output count
                if (!string.IsNullOrEmpty(tagName))
                {
                    tagList.Add((tagId, tagName));
                }
            }
            else if (parts.Length >= 2 && int.TryParse(parts[0].Trim(), out var idx))
            {
                // tags.csv: idx,name
                var tagName = parts[1].Trim().Trim('"');
                if (!string.IsNullOrEmpty(tagName))
                {
                    tagList.Add((idx, tagName));
                }
            }
            else
            {
                // tags.txt: name only (one line = one tag, order matters)
                var tagName = parts[0].Trim().Trim('"');
                if (!string.IsNullOrEmpty(tagName))
                {
                    tagList.Add((tagList.Count, tagName));
                }
            }
        }

        // Preserve row order (it must match model outputs)
        // Sorting by tag_id would break the mapping between model output indices and tags
        var tags = tagList.Select(t => t.Name).ToArray();

        return tags;
    }
}
