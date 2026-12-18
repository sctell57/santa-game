using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// A wing doorway off the Great Hall that isn't playable yet (graybox). Looking at it names the
    /// wing; pressing Interact says what opens it, per the tiered gates in the design doc.
    /// Purely local: nothing changes for anyone else.
    /// </summary>
    public class WingGate : Interactable
    {
        [SerializeField] string wingName = "Wing";
        [SerializeField, TextArea] string message = "";

        /// <summary>Used by the level builder.</summary>
        public void Configure(string wingName, string message)
        {
            this.wingName = wingName;
            this.message = message;
        }

        public override bool RunsLocally => true;

        public override string Prompt(ElfInteractor who) => wingName;

        public override void Interact(ElfInteractor who)
        {
            ProceduralSfx.Play(Sfx.Rattle, transform.position, 0.4f, 0.8f);
            LevelHud.Toast(message, 6f);
        }
    }
}
