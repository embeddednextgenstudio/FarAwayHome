using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay.Social
{
    public sealed partial class SocialWorld
    {
        public bool CallBetween(string caller,string recipient,string activity,out string response)
        {
            if(caller==recipient||!People.TryGetValue(caller,out var from)||!from||!from.Available||
                !People.TryGetValue(recipient,out var to)||!to||!to.Available)
            {response="The contact is not available.";return false;}
            if(!CanContact(caller,recipient,1)||Ledger.Relation(recipient,caller).familiarity<3)
            {response="Give them time, or introduce yourselves in person first.";return false;}
            bool accepted=TryOuting(caller,recipient,activity,out response);
            Ledger.Contact(caller,recipient,"Would you like to meet for "+activity+"?",true,accepted,activity);
            Ledger.Contact(recipient,caller,response,true,accepted,activity);
            if(from.Resident)from.Resident.SetCalling(6);
            if(to.Resident)to.Resident.SetCalling(6);
            if(Player&&(Player.transform.position-from.transform.position).sqrMagnitude<144)
                Subtitle(from.DisplayName+" · phone: Would you like to meet for "+activity+"?\n"+to.DisplayName+": "+response,6);
            Save();return accepted;
        }
        void TickFemaleCalls()
        {
            // Women initiate plans too; each recipient can accept or decline independently.
            foreach(var woman in People.Values.Where(x=>x&&x.Female&&x.Available))
            {
                var known=Ledger.State.relationships.Where(x=>x.subject==woman.Id&&x.familiarity>=3&&x.trust>=8)
                    .OrderByDescending(x=>x.trust).FirstOrDefault(x=>People.ContainsKey(x.actor)&&CanContact(woman.Id,x.actor,3));
                if(known==null)continue;
                CallBetween(woman.Id,known.actor,"cafe",out _);break;
            }
        }
    }
}
