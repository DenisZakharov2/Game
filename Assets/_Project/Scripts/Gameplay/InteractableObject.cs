using System;
using UnityEngine;
using TimeMachine.Core;

namespace TimeMachine.Gameplay
{
    public class InteractableObject : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactionId = "INT_Default";
        [SerializeField] private string promptLabel = "Осмотреть объект";
        [SerializeField] private string linkedTaskId = "";
        [SerializeField] private string linkedLoreId = "";
        [SerializeField] private bool singleUse = true;

        private bool _used;

        public event Action OnInteracted;

        public string InteractionId => interactionId;
        public string PromptLabel => promptLabel;
        public bool CanInteract => !singleUse || !_used;

        private void Awake()
        {
            Collider[] colliders = GetComponents<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null && colliders[i].isTrigger)
                {
                    return;
                }
            }

            // Гарантируем зону взаимодействия вокруг объекта, даже если у него есть твёрдый коллайдер.
            Vector3 scale = transform.lossyScale;
            float maxScale = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z))));
            SphereCollider trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 2.2f / maxScale;
        }

        public void Configure(string id, string prompt, string taskId, bool isSingleUse)
        {
            interactionId = id;
            promptLabel = prompt;
            linkedTaskId = taskId;
            singleUse = isSingleUse;
        }

        public void SetLinkedLoreId(string loreId)
        {
            linkedLoreId = loreId;
        }

        public void Interact(string actorId)
        {
            if (!CanInteract)
            {
                return;
            }
            if (singleUse)
            {
                _used = true;
                GameEventBus.RaiseInteractableCleared();
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx("SFX-02");
            }

            if (!string.IsNullOrEmpty(linkedLoreId))
            {
                GameEventBus.RaiseLoreCardUnlocked(linkedLoreId);
            }

            if (!string.IsNullOrEmpty(linkedTaskId))
            {
                GameEventBus.RaiseTaskRequested(linkedTaskId);
            }

            OnInteracted?.Invoke();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!CanInteract)
            {
                return;
            }
            if (other.CompareTag("Player") || other.GetComponent<PlayerController>() != null)
            {
                GameEventBus.RaiseInteractableFocused(this);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player") || other.GetComponent<PlayerController>() != null)
            {
                GameEventBus.RaiseInteractableCleared();
            }
        }
    }
}
