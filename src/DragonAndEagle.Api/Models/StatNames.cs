namespace DragonAndEagle.Api.Models;

/// <summary>
/// 規則引擎會特別處理的屬性名稱。
/// </summary>
/// <remarks>
/// 只列出程式邏輯真的會參照的幾個；臂力、身法、劍法、輕功等一律以字串當 key 存在
/// <see cref="PlayerState.Stats"/> 裡，不做列舉——遊戲仍在更新，攻略資料是外部 JSON，
/// 新增一個屬性不該需要改 C# 程式碼。
/// </remarks>
public static class StatNames
{
    /// <summary>道德。攻略的核心資源：前期壓 5 以下換低道德隊友與黑店，後期拉到 25 換衡山派獎勵。</summary>
    public const string Morality = "道德";

    /// <summary>悟性。部分武學要求悟性夠高，另有幾門反而要求悟性夠低。</summary>
    public const string Comprehension = "悟性";

    /// <summary>等級。隊友個人線多半要求等級 80。</summary>
    public const string Level = "等級";
}
