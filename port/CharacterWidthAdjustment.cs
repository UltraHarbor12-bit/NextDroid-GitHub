using UnityEngine;

/// <summary>
/// Compatibility component for PCSH00261 (Asia/English rePatch) UI text boxes
/// referencing CharacterWidthAdjustment (m_leftSpace).
/// </summary>
public class CharacterWidthAdjustment : MonoBehaviour
{
    public float m_leftSpace;

    private void OnEnable()
    {
        // Preserve auto-sized and scrolling layouts. Only fit fixed translated labels.
        NextDroid.NextDroidTextFit.Attach(GetComponent<UnityEngine.UI.Text>());
        var label = GetComponent<UILabel>();
        if (label != null && label.overflowMethod == UILabel.Overflow.ClampContent &&
            Language.systemLaungage == SystemLanguage.ChineseTraditional)
            label.overflowMethod = UILabel.Overflow.ShrinkContent;
    }

}
