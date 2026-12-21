using Virial.Assignable;
using Virial.Game;
using Virial.Text;

namespace Virial.Media;

/// <summary>
/// ヘルプ画面のお役立ちコラム。
/// </summary>
/// <param name="Id">コラムの識別子。</param>
/// <param name="Title">コラムの見出し。</param>
/// <param name="Document">コラムを開いたときに表示するドキュメント。</param>
public record HelpColumnEntry(string Id, TextComponent Title, IDocument Document);

/// <summary>
/// 死因。
/// </summary>
/// <param name="Tag">死因を表すタグ。</param>
/// <param name="Detail">死因の説明。</param>
public record DeathCauseEntry(CommunicableTextTag Tag, TextComponent? Detail);

/// <summary>
/// 追加勝利の判定段階。
/// </summary>
/// <param name="Assignable">追加勝利の判定を行う役職やモディファイア。</param>
/// <param name="Phase">追加勝利の判定段階。</param>
/// <param name="Detail">どのようなときに追加勝利するかの説明。</param>
/// <param name="DetailDependsOnSettings">設定によって追加勝利の条件が変わるかどうか。</param>
public record ExtraWinPhaseEntry(DefinedAssignable Assignable, ExtraWinCheckPhase Phase, TextComponent? Detail, bool DetailDependsOnSettings);

/// <summary>
/// 本来とは異なる勝利優先度で発生しうる特殊な勝利。
/// </summary>
/// <param name="GameEnd">発生する勝利。</param>
/// <param name="Priority">この場合に用いられる勝利優先度。</param>
public record SpecialGameEndEntry(GameEnd GameEnd, int Priority);

/// <summary>
/// マップ上に出現するオブジェクトです。
/// </summary>
/// <param name="Id">オブジェクトの識別子。</param>
/// <param name="Name">オブジェクトの名前。</param>
/// <param name="Image">オブジェクトの代表的な画像。</param>
/// <param name="Type">オブジェクトの出現ルール。</param>
public record MapObjectEntry(string Id, TextComponent Name, Image Image, MapObjectType Type);

/// <summary>
/// ゲームのシステムを説明するために必要な情報を集約します。
/// </summary>
public interface KnowledgeBase
{
    /// <summary>
    /// ヘルプ画面のお役立ちコラムを登録します。
    /// </summary>
    /// <param name="id">コラムの識別子。</param>
    /// <param name="title">コラムの見出し。</param>
    /// <param name="document">コラムを開いたときに表示するドキュメント。</param>
    void RegisterHelpColumn(string id, TextComponent title, IDocument document);

    /// <summary>
    /// 登録されているお役立ちコラム。
    /// </summary>
    IEnumerable<HelpColumnEntry> HelpColumns { get; }

    /// <summary>
    /// 死因を登録します。
    /// </summary>
    /// <param name="tag">死因を表すタグ。</param>
    /// <param name="detail">死因の説明。</param>
    void RegisterDeathCause(CommunicableTextTag tag, TextComponent? detail = null);

    /// <summary>
    /// 登録されている死因。
    /// </summary>
    IEnumerable<DeathCauseEntry> DeathCauses { get; }

    /// <summary>
    /// 役職やモディファイアが追加勝利の判定を行う段階を登録します。
    /// </summary>
    /// <param name="assignable">追加勝利の判定を行う役職やモディファイア。</param>
    /// <param name="phase">追加勝利の判定段階。</param>
    /// <param name="withDetail">追加勝利の説明を含めるかどうか。trueの場合、"role.(内部名).extraWin.tips"の翻訳を説明として用います。</param>
    /// <param name="detailDependsOnSettings">設定によって追加勝利の条件が変わるかどうか。</param>
    void RegisterExtraWinPhase(DefinedAssignable assignable, ExtraWinCheckPhase phase, bool withDetail = false, bool detailDependsOnSettings = false);

    /// <summary>
    /// 登録されている追加勝利の判定段階。
    /// </summary>
    IEnumerable<ExtraWinPhaseEntry> ExtraWinPhases { get; }

    /// <summary>
    /// 本来とは異なる勝利優先度で発生しうる特殊な勝利を登録します。
    /// </summary>
    /// <param name="gameEnd">発生する勝利。</param>
    /// <param name="priority">この場合に用いられる勝利優先度。</param>
    void RegisterSpecialGameEnd(GameEnd gameEnd, int priority);

    /// <summary>
    /// 登録されている特殊な勝利。
    /// </summary>
    IEnumerable<SpecialGameEndEntry> SpecialGameEnds { get; }

    /// <summary>
    /// マップ上に出現するオブジェクトを登録します。
    /// </summary>
    /// <param name="id">オブジェクトの識別子。</param>
    /// <param name="name">オブジェクトの名前。</param>
    /// <param name="image">オブジェクトの代表的な画像。</param>
    /// <param name="type">オブジェクトの出現ルール。<see cref="IMapObjectSpawner"/>に渡すものと同じ値を指定します。</param>
    void RegisterMapObject(string id, TextComponent name, Image image, MapObjectType type);

    /// <summary>
    /// 登録されているマップ上のオブジェクトです。
    /// </summary>
    IEnumerable<MapObjectEntry> MapObjects { get; }

    /// <summary>
    /// 選択可能なマップのIDです。
    /// </summary>
    IEnumerable<byte> MapIds { get; }

    /// <summary>
    /// マップの名前を取得します。
    /// </summary>
    /// <param name="mapId">マップのID。</param>
    /// <returns>マップの名前。</returns>
    string GetMapName(byte mapId);

    /// <summary>
    /// 指定の出現ルールに合うオブジェクトが出現しうる位置を取得します。
    /// </summary>
    /// <param name="mapId">マップのID。</param>
    /// <param name="type">オブジェクトの出現ルール。</param>
    /// <returns>出現しうる位置。</returns>
    IEnumerable<Virial.Compat.Vector2> GetMapObjectPoints(byte mapId, MapObjectType type);

    /// <summary>
    /// 定義されているゲーム終了。
    /// </summary>
    IEnumerable<GameEnd> GameEnds { get; }
}
