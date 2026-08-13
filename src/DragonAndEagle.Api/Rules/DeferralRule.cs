using DragonAndEagle.Api.Models;

namespace DragonAndEagle.Api.Rules;

/// <summary>
/// 一則還沒做的事件，現在該擺在待辦的哪一段。
/// </summary>
/// <remarks>
/// 名字用英文而不是像 <see cref="EventKind"/> 那樣用中文，是刻意的分界：
/// <c>kind</c> 是人一筆一筆打進 <c>events.json</c> 的，寫中文才讀得下去；這個列舉沒有
/// 任何人手寫，是程式算出來的，跟 <see cref="ExclusionReason"/>、<see cref="RequirementStatus"/>
/// 同一類，跟著它們用英文。
/// </remarks>
public enum PlanPlacement
{
    /// <summary>現在就能做。</summary>
    Todo,

    /// <summary>條件之前不夠、現在夠了，而且進度已經走過它了——回頭補。</summary>
    Revisit,

    /// <summary>條件還沒到。夠了會自己跳回待辦，玩家不必記。</summary>
    WaitingOnRequirement,

    /// <summary>攻略叫你先記著位置，沒有程式判斷得了的條件。</summary>
    Remember,
}

/// <summary>
/// 決定一則事件現在該不該佔待辦的位置。
/// </summary>
/// <remarks>
/// 使用者的原話是「記下位置這個事件我不可能記的住，雖然我當下屬性不夠但我往後繼續遊戲
/// 就會忘了」。答案是**讓站記，不要讓人記**：條件不夠的先收起來，等玩家把屬性填上去，
/// 下一次要計畫時它自己浮回待辦，還標明是回頭補的。
///
/// 這裡只回答「做不做得到」，不回答「想不想看」。<see cref="EventKind.瑣事"/> 與
/// <see cref="EventKind.開局"/> 照樣是 <see cref="PlanPlacement.Todo"/>——它們是收合與否
/// 的顯示問題，歸前端管。後端擅自藏起來的話，API 就再也答不出「這個地圖總共有幾件事」。
/// </remarks>
public sealed class DeferralRule
{
    public PlanPlacement Place(GuideEvent e, RequirementOutcome requirements, ProgressPosition position)
    {
        // 錯過就沒了的事件永遠排最前面，條件夠不夠都一樣。條件不夠是「現在拿不到」，
        // 錯過是「以後永遠拿不到」——後者嚴重得多，不能被前者蓋掉。
        if (e.Missable) return PlanPlacement.Todo;

        if (!requirements.IsMet) return PlanPlacement.WaitingOnRequirement;

        // 條件到這裡都是滿足的，所以有條件而且已經走過頭的，就是當初被押後、現在補得回來的那些
        if (e.Requires.Count > 0 && e.Order < position.Order) return PlanPlacement.Revisit;

        // 「記住賭場位置」「大蛇先別進去」這種沒有條件可判，只能一直掛著當備忘，
        // 由玩家自己勾掉。放進主待辦的話它會卡在最前面，永遠是下一件事。
        return e.Kind == EventKind.回訪 ? PlanPlacement.Remember : PlanPlacement.Todo;
    }
}
