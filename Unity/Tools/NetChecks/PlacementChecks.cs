using System;

namespace BoxBoxBox
{
    public static class PlacementChecks
    {
        public static int Run()
        {
            int checks=0;
            void Check(bool ok,string message)
            {
                if(!ok) throw new InvalidOperationException("Hand contact: "+message);
                checks++;
            }
            PlacementContact contact=default;
            Check(!contact.Busy && contact.Visible(HoldMode.Empty)==HoldMode.Empty,"empty");
            foreach(HoldMode mode in Enum.GetValues(typeof(HoldMode)))
                Check(contact.Visible(mode)==mode,"inventory outside placement "+mode);

            foreach(var item in new[]{HoldMode.Wing,HoldMode.Fuel,HoldMode.Tires})
            {
                contact.Begin(item);
                Check(contact.Busy && contact.Visible(HoldMode.Empty)==item,"immediate socket ownership "+item);
                // Completion is driven by the part, never a fixed hand timer.
                for(int frame=0;frame<80;frame++)
                    if(!contact.Sample(true,false) || !contact.Busy || contact.Visible(HoldMode.Empty)!=item)
                        throw new InvalidOperationException("lost moving part");
                Check(contact.Sample(false,false) && !contact.Busy &&
                    contact.Visible(HoldMode.Empty)==item,"publish final pose "+item);
                Check(!contact.Sample(false,false) && contact.Visible(HoldMode.Empty)==HoldMode.Empty,"release "+item);
                contact.Begin(item);
                Check(!contact.Sample(true,true) && !contact.Busy &&
                    contact.Visible(HoldMode.Empty)==HoldMode.Empty,"other player takes over "+item);
                contact.Begin(item);
                contact=default;
                Check(!contact.Sample(true,false) && contact.Visible(HoldMode.Gun)==HoldMode.Gun,"reset "+item);
            }
            contact.Begin(HoldMode.Tires);
            Check(contact.Sample(true,false) && contact.Visible(HoldMode.Tires)==HoldMode.Tires &&
                contact.Busy,"remaining tire cannot be dropped mid-placement");
            Check(contact.Sample(false,false) && !contact.Sample(false,false) &&
                contact.Visible(HoldMode.Tires)==HoldMode.Tires,"retained support after stack split");
            contact.Begin(HoldMode.Wing);
            Check(contact.Sample(false,false) && !contact.Busy,"instant placement samples once");
            contact.Begin(HoldMode.Fuel);
            Check(contact.Sample(true,false) && contact.Busy && contact.Visible(HoldMode.Empty)==HoldMode.Fuel,
                "new contact does not inherit previous completion");
            return checks;
        }
    }
}
