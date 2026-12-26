using Markirator.Core.Inference.YoloModels;

namespace Markirator.App.ViewModels.Tagging;

public class YoloTagSettings
{
    public string ModelPath { get; set; } = string.Empty;
    public YoloTagMode Mode { get; set; } = YoloTagMode.Classification;
    public float Confidence { get; set; } = 0.25f;
    public int TopK { get; set; } = 20;
}
