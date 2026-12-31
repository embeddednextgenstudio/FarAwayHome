using System;
using System.Text.Json;
using FarAwayHome.Gameplay;

static class ExpeditionChecks
{
    static int checks;
    static void Check(bool ok)
    {
        if (!ok) throw new Exception("Failed check " + (checks+1));
        checks++;
    }

    static void Main()
    {
        foreach (var (rank,xp) in new[] { (1,0),(2,250),(5,1562),(10,6582),(15,16877),(20,34447),(25,61292),(30,99412) })
            Check(Expedition.Threshold(rank)==xp);
        for (int i=2;i<=30;i++)
        {
            int boundary=Expedition.Threshold(i);
            Check(new Expedition(new ExpeditionSnapshot { xp=boundary-1 }).Rank==i-1);
            Check(new Expedition(new ExpeditionSnapshot { xp=boundary }).Rank==i);
        }
        Check(Expedition.AddXp(249,1)==250 && Expedition.AddXp(249,-1)==249 && Expedition.AddXp(249,0)==249);
        Check(Expedition.AddXp(1000,int.MaxValue)==99412);
        var e=new Expedition();
        Check(e.Points(0)==1 && e.Points(1)==1);
        Check(!e.Buy(0,0,()=>false) && e.Data.maximus.Count==0);
        Check(e.Buy(1,4,()=>true) && !e.Buy(1,4,()=>true) && !e.Buy(1,0,()=>true));
        Check(!e.Buy(2,0,()=>true) && !e.Buy(0,-1,()=>true));
        int events=0;
        e.Earned+=(x,r)=>events++;
        Check(e.Award(Milestone.Moon,1) && e.Rank==3 && e.Data.colonyHundredths==630);
        Check(!e.Award(Milestone.Moon,0) && !e.Award((Milestone)999,0) && events==1);
        e.Data.maxime.Add("future");
        var options=new JsonSerializerOptions{IncludeFields=true};
        var restored=new Expedition(JsonSerializer.Deserialize<ExpeditionSnapshot>(JsonSerializer.Serialize(e.Data,options),options));
        Check(restored.Data.maxime.Contains("future") && restored.Points(1)==2 && !restored.Award(Milestone.Moon,0));
        for(int i=0;i<100;i++) Check(restored.Factor(i%2,4)==(i%2==0?1f:1.05f));
        var cap=new Expedition(new ExpeditionSnapshot{xp=int.MaxValue,colonyHundredths=9999});
        Check(cap.Award(Milestone.Moon,0) && cap.Data.xp==99412 && cap.Points(0)==30 && cap.Data.colonyHundredths==10000);
        var campaign = new Expedition();
        Check(!campaign.Buy(0,2,()=>true));
        Check(!campaign.AssaultDefeat(-1) && !campaign.AssaultDefeat(10));
        for (int i=0;i<10;i++) Check(campaign.AssaultDefeat(i) && !campaign.AssaultDefeat(i));
        Check(campaign.Data.xp==325);
        foreach (Milestone id in Enum.GetValues<Milestone>()) Check(campaign.Award(id,0) && !campaign.Award(id,1));
        Check(campaign.Rank>=6 && campaign.Rank<=9);
        Check(!campaign.Buy(0,5,()=>true));
        Check(campaign.Buy(0,1,()=>true) && campaign.Buy(0,5,()=>true));
        Check(campaign.Points(0)==campaign.Rank-3 && campaign.Points(1)==campaign.Rank);
        campaign.Data.maximus.Reverse();
        var reload = new Expedition(campaign.Data);
        Check(reload.Has(0,5) && reload.Factor(0,5)==1.10f && reload.Factor(1,5)==1f);
        var low = new Expedition(new ExpeditionSnapshot {xp=1561});
        Check(low.Buy(1,1,()=>true) && !low.Buy(1,5,()=>true));
        Console.WriteLine(checks+" expedition checks passed");
    }
}
