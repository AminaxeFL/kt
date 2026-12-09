using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.VFX;

namespace MagicPortalVFX
{
    public class PortalController : MonoBehaviour
    {
        private VisualEffect _vfx;
        private Light _portalLight;
        private bool _portalActive = true;

        public bool PortalActive
        {
            get => _portalActive;
            set => SetPortalActive(value);
        }

        private void Awake()
        {
            _vfx = GetComponent<VisualEffect>();
            _portalLight = GetComponentInChildren<Light>();
            ApplyState();
        }

        private void Update()
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame)
            {
                TogglePortal();
            }
        }

        public void TogglePortal()
        {
            SetPortalActive(!_portalActive);
        }

        public void SetPortalActive(bool active)
        {
            _portalActive = active;
            ApplyState();
        }

        private void ApplyState()
        {
            _vfx.SetBool("PortalActive", _portalActive);
            _portalLight.enabled = _portalActive;
        }
    }
}
