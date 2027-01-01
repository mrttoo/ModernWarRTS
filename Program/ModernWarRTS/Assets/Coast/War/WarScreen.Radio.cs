namespace Coast
{
    sealed partial class WarScreen
    {
        // WarData.Units order. Keep the crew's voice consistent across calls.
        static readonly (string call,float pitch)[] Crew={
            ("Rifles",1f), ("Armor",1f), ("Battery",1f), ("Fleet",1f),
            ("Fleet",.96f), ("Air",1f), ("Air",.94f), ("Air",.98f),
            ("Support",1f), ("Rifles",.95f), ("Armor",1.05f), ("Armor",.94f),
            ("Fleet",1.06f), ("Fleet",1.03f), ("Air",1.07f), ("Air",1.04f)
        };

        void Reply(int kind,string action)
        {
            if(sound==null||(uint)kind>=Crew.Length)return;
            var voice=Crew[kind];
            sound.UnitReply(voice.call,action,voice.pitch);
        }

        void SelectParty(WarRun party,bool fleet=false)
        {
            if(party==null||party.Phase>=4||party.WaitingRefill)return;
            var leg=fleet?WarLeg.Fleet:current==1?view.CurrentLeg(party):WarLeg.Road;
            int kind=WarView.TravelKind(party,leg);
            if(kind<0)kind=party.Squad.Find(u=>u.Health>0)?.Kind??-1;
            Reply(kind,"Select");
        }

        // Capture the speaker before sending. A local order can move the
        // units out of the roster, and a server reply replaces the snapshot.
        (int kind,string action) CommandReply(WarCommand command)
        {
            if(sound==null||C==null)return default;
            switch(command.Op)
            {
                case "guard":
                    var guard=C.Units.Find(u=>u.Id==command.A);
                    return guard is {Guard:false}?(guard.Kind,"Select"):default;
                case "fight":
                    var team=formation?.Squad;
                    if(team==null)return default;
                    static bool Armed(WarUnit unit)=>unit.Slot>=0&&unit.Health>0&&unit.Kind is not (4 or 7);
                    var lead=picked>=0&&picked<team.Count&&Armed(team[picked])?team[picked]:team.Find(Armed);
                    return (lead?.Kind??-1,"Attack");
                case "march":case "columnAid":case "aid":case "answerCall":
                case "recall":case "homeRecall":case "detour":
                    if(command.Op=="recall"&&C.RunAt(command.Column)?.WaitingRefill==true)return default;
                    int kind=command.Ids is {Length:>0}?
                        C.Units.Find(u=>u.Id==command.Ids[0])?.Kind??-1:
                        C.RunAt(command.Column)?.Squad.Find(u=>u.Health>0)?.Kind??-1;
                    return (kind,"Move");
                default:return default;
            }
        }

        (int kind,string action) pendingReply;
        void ConfirmReply()
        {
            if(pendingReply.action==null||game.Busy&&!game.Lost)return;
            if(!game.Lost&&string.IsNullOrEmpty(game.Error))Reply(pendingReply.kind,pendingReply.action);
            pendingReply=default;
        }
    }
}
