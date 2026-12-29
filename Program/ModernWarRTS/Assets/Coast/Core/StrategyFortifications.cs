namespace Coast
{
    internal enum Fortification : byte { None, Crater, Trench, Bunker }

    internal sealed partial class StrategyMatch
    {
        internal bool FortificationsEnabled=true;
        internal static int BuildTicks(Fortification type)=>(type==Fortification.Bunker?8:4)*Battle.Hz;

        internal bool CanBuild(StrategyUnit u,Fortification type)=>CanBuild(u,type,ActingTeam);

        bool CanBuild(StrategyUnit u,Fortification type,int team)
        {
            if(!FortificationsEnabled||Finished||u==null||u.team!=team||u.hp<=0||
               u.kind!=Kind.Infantry||u.next!=null||u.fireOrigin!=null||u.building!=Fortification.None||
               !u.tile.Buildable||type is not (Fortification.Trench or Fortification.Bunker))return false;
            if(u.tile.fort!=Fortification.None&&(type!=Fortification.Bunker||u.tile.fort==Fortification.Bunker))
                return false;
            foreach(var other in Units)
                if(other.tile==u.tile&&other.hp>0&&other.building!=Fortification.None)return false;
            return true;
        }

        internal bool BuildCover(StrategyUnit u,Fortification type)=>BuildCover(u,type,ActingTeam);

        bool BuildCover(StrategyUnit u,Fortification type,int team)
        {
            if(!CanBuild(u,type,team)||!Units.Contains(u))return false;
            Halt(u);
            u.building=type;
            u.finishBuild=Ticks+BuildTicks(type);
            u.target=null;
            u.targetBase=null;
            return true;
        }

        void AdvanceConstruction(StrategyUnit u)
        {
            if(u.next!=null||u.fireOrigin!=null||!u.tile.Buildable||
               u.tile.fort==Fortification.Bunker||u.building==Fortification.Trench&&u.tile.fort!=Fortification.None)
                u.building=Fortification.None;
            else if(Ticks>=u.finishBuild)
            {
                u.tile.SetFort(u.building);
                u.building=Fortification.None;
            }
        }

        // Resolve once per shell after every squad has rolled against the original cover.
        // Ducking protects the occupant, not the structure absorbing the impact.
        void ResolveGroundImpact(StrategyUnit shooter)
        {
            if(!FortificationsEnabled)return;
            bool indirect=Rules.Indirect(shooter.kind);
            if(!indirect&&shooter.kind is not (Kind.Frigate or Kind.Destroyer))return;
            var tile=shooter.lastVictim?.Ground==true?shooter.lastVictim.Location:shooter.lastBase?.tile;
            if(tile==null)return;
            int damage=shooter.Spec.damage;
            if(tile.Buildable&&tile.fort==Fortification.None&&!shooter.missed)
                tile.SetFort(Fortification.Crater);
            else DamageCover(tile,damage);
            // Even an empty adjacent emplacement can catch shrapnel.
            if(indirect)
                foreach(int id in tile.neighbors)DamageCover(Tiles[id],damage/2);
        }

        void DamageCover(StrategyTile tile,int damage)
        {
            if(!tile.DamageFort(damage))return;
            // An upgrade loses its foundation. Rebuilding requires a fresh order.
            foreach(var u in Units)
                if(u.tile==tile&&u.building!=Fortification.None)u.building=Fortification.None;
        }

        static int HitChance(StrategyUnit target,bool indirect)
        {
            if(target.Sheltered)return 100-target.tile.CoverPercent;
            return indirect||!target.Ground?100:target.Location.HitChance;
        }
    }
}
