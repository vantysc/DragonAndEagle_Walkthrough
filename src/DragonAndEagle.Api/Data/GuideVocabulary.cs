namespace DragonAndEagle.Api.Data;

/// <summary>
/// 路線與出身的完整清單。
/// </summary>
/// <remarks>
/// 這兩種名字在資料裡到處出現（事件的 <c>routes</c>、選項的 <c>route</c>、<c>originExclusive</c>），
/// 全是手打的中文字串，而且是**封閉集合**——路線最後只有 11 條，出身只有 2 種。列成一份清單當
/// 唯一來源之後，驗證器才擋得住錯字，前端也才能在玩家還沒遇到任何專屬事件時就把選項全列出來。
///
/// 取得物（隊友、武功、道具）刻意不放這裡：那是開放集合，會長到數百個，維護清單的成本比錯字
/// 還高。那邊改用「<c>locks</c> 的每一項都要有某個 <c>unlocks</c> 對得上」這條交叉檢查擋錯字。
/// </remarks>
public sealed record GuideVocabulary
{
    public static readonly GuideVocabulary Empty = new();

    /// <summary>
    /// 所有互斥路線的名字。第 15–21 篇謄進來時會再補上全真線、東書線、少林寺線、小江東線、
    /// 衡山線、北孤線、西博線、金烏線。
    /// </summary>
    public IReadOnlyList<string> Routes { get; init; } = [];

    /// <summary>所有出身的名字。</summary>
    public IReadOnlyList<string> Origins { get; init; } = [];
}
