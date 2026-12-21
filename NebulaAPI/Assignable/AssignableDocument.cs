using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Virial.Compat;
using Virial.Helpers;

namespace Virial.Assignable;

public record AssignableDocumentReplacement(string Key, string Replacement);
public record AssignableDocumentImage(Virial.Media.Image Image, string Content);

/// <summary>
/// Tipsの1項目です。説明文の翻訳キーのみ、もしくは説明文の翻訳キーとプレゼンテーションの組を表します。
/// </summary>
public class AssignableDocumentTip
{
    public string TranslationKey { get; }
    public Virial.Media.Presentations.Presentation? Presentation { get; }

    /// <summary>
    /// プレゼンテーションの表示枠の高さです。nullの場合は既定の高さで表示します。
    /// </summary>
    public float? Height { get; }

    private AssignableDocumentTip(string translationKey, Virial.Media.Presentations.Presentation? presentation, float? height)
    {
        TranslationKey = translationKey;
        Presentation = presentation;
        Height = height;
    }

    public static implicit operator AssignableDocumentTip(string translationKey) => new(translationKey, null, null);
    public static implicit operator AssignableDocumentTip((string translationKey, Virial.Media.Presentations.Presentation presentation) tip) => new(tip.translationKey, tip.presentation, null);
    public static implicit operator AssignableDocumentTip((string translationKey, Virial.Media.Presentations.Presentation presentation, float height) tip) => new(tip.translationKey, tip.presentation, tip.height);
}

public interface IAssignableDocument
{
    bool HasWinCondition => false;
    bool HasTips => false;
    bool HasAbility => false;
    IEnumerable<AssignableDocumentReplacement> GetDocumentReplacements() { yield break; }
    IEnumerable<AssignableDocumentImage> GetDocumentImages() { yield break; }

    /// <summary>
    /// Tipsの内容です。HasTipsがtrueの場合に使用されます。nullを返すと、従来通り説明文のみのTipsになります。
    /// </summary>
    IEnumerable<AssignableDocumentTip>? GetTips() => null;

    /// <summary>
    /// 通常のキルクールダウンと比較して「より短い」「と同じ」「より長い」の3パターンに場合分けします。
    /// </summary>
    /// <param name="key"></param>
    /// <param name="translationKey"></param>
    /// <param name="cooldown"></param>
    /// <returns></returns>
    static protected AssignableDocumentReplacement GetComparisonWithKillCooldown(string key, string translationKey, float cooldown) =>
        new(key, NebulaAPI.Language.Translate(translationKey + ((cooldown - NebulaAPI.AmongUs.VanillaKillCooldown) switch
        {
            > 0f => ".longer",
            < 0f => ".shorter",
            _ => ".just"
        })));

    static protected IEnumerable<AssignableDocumentReplacement> GetComparisonWithKillCooldown(string key, string secKey, string translationKey, float cooldown)
    {
        yield return new("%SEC%", cooldown.DecimalToString("1"));
        yield return GetComparisonWithKillCooldown(key, translationKey, cooldown);
    }

    static protected AssignableDocumentReplacement GetKeyInput(string key, VirtualKeyInput input) => new(key, "<client>" + NebulaAPI.Language.Translate(input) + "</client>");

    /// <summary>
    /// 死因の名前に置き換えます。
    /// </summary>
    /// <param name="key"></param>
    /// <param name="deathCause"></param>
    /// <returns></returns>
    static protected AssignableDocumentReplacement GetDeathCause(string key, Virial.Text.CommunicableTextTag deathCause) => new(key, NebulaAPI.Language.Translate(deathCause.TranslationKey));
}
