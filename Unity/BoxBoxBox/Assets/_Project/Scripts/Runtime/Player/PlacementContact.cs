namespace BoxBoxBox
{
    public enum HoldMode { Empty, Tires, Gun, Jack, Wing, Fuel, Pressure }

    // Inventory may already belong to a socket while the gloves are still
    // pushing the item. Publish the contact through its final rendered pose.
    internal struct PlacementContact
    {
        HoldMode placing;
        bool sampledEnd;
        internal bool Busy => placing!=HoldMode.Empty && !sampledEnd;
        internal HoldMode Visible(HoldMode inventory) => placing==HoldMode.Empty?inventory:placing;

        internal void Begin(HoldMode item)
        {
            placing=item;
            sampledEnd=false;
        }

        // Called once in PlayerHands.LateUpdate before FPSHands and the
        // network snapshot. A teammate taking the part ends our contact.
        internal bool Sample(bool moving,bool reclaimed)
        {
            if(!Busy || reclaimed)
            {
                this=default;
                return false;
            }
            sampledEnd=!moving;
            return true;
        }
    }
}
