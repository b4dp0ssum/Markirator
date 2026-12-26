using System.Numerics;

namespace Markirator.Core.Inference.Clip;

internal static class ClipVectors
{
    public static float[] Normalize(float[] vector)
    {
        double squaredLength = 0;

        foreach (var value in vector)
        {
            if (!float.IsFinite(value))
                throw new InvalidDataException("Embedding contains non-finite values.");

            squaredLength += (double)value * value;
        }

        if (squaredLength <= 0)
            throw new InvalidDataException("Embedding has zero length.");

        var length = Math.Sqrt(squaredLength);

        return [.. vector.Select(x => (float)(x / length))];
    }

    public static float Dot(float[] left, float[] right)
    {
        var sum = Vector<float>.Zero;
        var i = 0;

        for (; i <= left.Length - Vector<float>.Count; i += Vector<float>.Count)
            sum += new Vector<float>(left, i) * new Vector<float>(right, i);

        var result = Vector.Sum(sum);

        for (; i < left.Length; i++)
            result += left[i] * right[i];

        return Math.Clamp(result, -1f, 1f);
    }
}
