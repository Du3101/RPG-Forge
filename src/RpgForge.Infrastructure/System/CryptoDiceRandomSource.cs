using System.Security.Cryptography;
using RpgForge.Domain.Dice;

namespace RpgForge.Infrastructure.System;

public sealed class CryptoDiceRandomSource : IDiceRandomSource
{
    public int RollDie(int faces)
    {
        if (faces < DiceEvaluationLimits.MinFaces || faces > DiceEvaluationLimits.MaxFaces)
        {
            throw new ArgumentOutOfRangeException(nameof(faces));
        }

        return RandomNumberGenerator.GetInt32(1, faces + 1);
    }
}
