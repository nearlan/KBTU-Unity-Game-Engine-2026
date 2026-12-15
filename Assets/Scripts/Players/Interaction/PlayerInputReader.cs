using UnityEngine;
using UnityEngine.InputSystem;

namespace RUSH.Players.Interaction
{
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private string actionMapName = "Player";

        private InputActionMap actionMap;
        private InputAction move;
        private InputAction look;
        private InputAction attack;
        private InputAction aim;
        private InputAction reload;
        private InputAction drop;
        private InputAction interact;
        private InputAction sprint;
        private InputAction jump;
        private InputAction crouch;
        private InputAction[] hands;
        private InputAction cycleWeapon;
        private InputAction inventory;
        private InputAction rotateItem;

        public Vector2 Move => move.ReadValue<Vector2>();
        public Vector2 Look => look.ReadValue<Vector2>();
        public bool AttackPressed => attack.WasPressedThisFrame();
        public bool AttackHeld => attack.IsPressed();
        public bool AimPressed => aim.WasPressedThisFrame();
        public bool AimHeld => aim.IsPressed();
        public bool ReloadPressed => reload.WasPressedThisFrame();
        public bool DropPressed => drop.WasPressedThisFrame();
        public bool InteractPressed => interact.WasPressedThisFrame();
        public bool InteractHeld => interact.IsPressed();
        public bool SprintHeld => sprint.IsPressed();
        public bool JumpPressed => jump.WasPressedThisFrame();
        public bool CrouchPressed => crouch.WasPressedThisFrame();
        public bool CrouchHeld => crouch.IsPressed();
        public int HandSlotCount => hands.Length;
        public float CycleWeapon => cycleWeapon.ReadValue<float>();
        public bool InventoryPressed => inventory.WasPressedThisFrame();
        public bool RotateItemPressed => rotateItem.WasPressedThisFrame();

        private void Awake()
        {
            InputActionAsset asset = actions != null ? actions : InputSystem.actions;
            actionMap = asset.FindActionMap(actionMapName, true);

            move = Find("Move");
            look = Find("Look");
            attack = Find("Attack");
            aim = Find("Aim");
            reload = Find("Reload");
            drop = Find("Drop");
            interact = Find("Interact");
            sprint = Find("Sprint");
            jump = Find("Jump");
            crouch = Find("Crouch");
            hands = new[] { Find("Hand1"), Find("Hand2"), Find("Hand3"), Find("Hand4") };
            cycleWeapon = Find("CycleWeapon");
            inventory = Find("Inventory");
            rotateItem = Find("RotateItem");
        }

        private InputAction Find(string actionName) => actionMap.FindAction(actionName, true);

        public bool HandSlotPressed(int index)
        {
            return index >= 0 && index < hands.Length && hands[index].WasPressedThisFrame();
        }

        private void OnEnable()
        {
            actionMap.Enable();
        }

        private void OnDisable()
        {
            actionMap.Disable();
        }
    }
}
