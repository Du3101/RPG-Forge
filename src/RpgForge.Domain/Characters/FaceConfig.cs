using RpgForge.Domain.Common;

namespace RpgForge.Domain.Characters;

public sealed record FaceConfig
{
    public const string DefaultHeadId = "core.m1.head.classic";
    public const string DefaultEyesId = "core.m1.face.eyes.determined";
    public const string DefaultEyebrowsId = "core.m1.face.brows.neutral";
    public const string DefaultMouthId = "core.m1.face.mouth.neutral";

    public string HeadId { get; }
    public string EyesId { get; }
    public string EyebrowsId { get; }
    public string MouthId { get; }
    public string? DetailId { get; }

    public static FaceConfig Default { get; } = new(
        DefaultHeadId,
        DefaultEyesId,
        DefaultEyebrowsId,
        DefaultMouthId,
        null);

    private FaceConfig(
        string headId,
        string eyesId,
        string eyebrowsId,
        string mouthId,
        string? detailId)
    {
        HeadId = headId;
        EyesId = eyesId;
        EyebrowsId = eyebrowsId;
        MouthId = mouthId;
        DetailId = detailId;
    }

    public static Result<FaceConfig> Create(
        string? headId,
        string? eyesId,
        string? eyebrowsId,
        string? mouthId,
        string? detailId = null)
    {
        if (string.IsNullOrWhiteSpace(headId) ||
            string.IsNullOrWhiteSpace(eyesId) ||
            string.IsNullOrWhiteSpace(eyebrowsId) ||
            string.IsNullOrWhiteSpace(mouthId))
        {
            return Result<FaceConfig>.Failure(ErrorCode.AssetNotFound, "face");
        }

        var normalizedDetail = string.IsNullOrWhiteSpace(detailId) ? null : detailId.Trim();
        return Result<FaceConfig>.Success(new FaceConfig(
            headId.Trim(),
            eyesId.Trim(),
            eyebrowsId.Trim(),
            mouthId.Trim(),
            normalizedDetail));
    }

    public FaceConfig WithHead(string headId) => new(headId.Trim(), EyesId, EyebrowsId, MouthId, DetailId);
    public FaceConfig WithEyes(string eyesId) => new(HeadId, eyesId.Trim(), EyebrowsId, MouthId, DetailId);
    public FaceConfig WithEyebrows(string eyebrowsId) => new(HeadId, EyesId, eyebrowsId.Trim(), MouthId, DetailId);
    public FaceConfig WithMouth(string mouthId) => new(HeadId, EyesId, EyebrowsId, mouthId.Trim(), DetailId);
    public FaceConfig WithDetail(string? detailId) =>
        new(HeadId, EyesId, EyebrowsId, MouthId, string.IsNullOrWhiteSpace(detailId) ? null : detailId.Trim());
}
