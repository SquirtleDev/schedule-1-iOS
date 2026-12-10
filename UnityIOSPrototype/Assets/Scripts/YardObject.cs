using UnityEngine;

namespace Nightshift.UnityYard
{
    public sealed class YardObject : MonoBehaviour
    {
        [SerializeField] private bool deliveryLocker;
        [SerializeField] private Supply supply;
        [SerializeField] private string labelText;

        public string Prompt => deliveryLocker ? "Use " + labelText : "Pick up " + labelText;

        public void ConfigurePickup(Supply item, string display)
        {
            deliveryLocker = false;
            supply = item;
            labelText = display;
        }

        public void ConfigureLocker()
        {
            deliveryLocker = true;
            labelText = "dispatch locker";
        }

        public bool Use(YardInventory inventory, ref bool delivered, out string message)
        {
            if (deliveryLocker)
            {
                if (delivered)
                {
                    message = "Dispatch complete.";
                    return false;
                }
                if (!inventory.TryDeliverKit())
                {
                    message = "The locker needs one filter and one power cell.";
                    return false;
                }
                delivered = true;
                message = "Dispatch complete. Both parts delivered.";
                return true;
            }

            if (!inventory.TryAdd(supply, 1))
            {
                message = "Inventory is full.";
                return false;
            }

            message = labelText + " added to inventory.";
            gameObject.SetActive(false);
            return true;
        }
    }
}
