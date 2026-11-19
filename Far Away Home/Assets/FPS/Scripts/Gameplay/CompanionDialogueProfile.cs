using UnityEngine;
namespace FarAwayHome.Gameplay {
 [CreateAssetMenu(menuName="Far Away Home/Companion Dialogue Voice Profile")]
 public sealed class CompanionDialogueProfile:ScriptableObject {
  [Tooltip("Dialogue text and voice clips shared by every instance of this character.")]
  public CompanionDialogue.DialogueTopic[] Topics;
  public CompanionGameplayLine[] GameplayLines;
 }
}
