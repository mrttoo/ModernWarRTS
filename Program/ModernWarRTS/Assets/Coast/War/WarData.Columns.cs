using System;
using System.Collections.Generic;

namespace Coast
{
    [Serializable] public class WarColumn
    {
        public WarRun Run,Suspended;
        public WarRecord Sortie;
        public bool HasRun,HasBattle;
    }

    public partial class WarCompany
    {
        // Slot zero keeps the original wire and save fields. Additional slots
        // never renumber, even when an earlier column is recalled or dismissed.
        public const int ColumnCount=3;
        public List<WarColumn> Columns=new();

        // Keep the original all-on flag for old saves. A partial selection
        // belongs to stable slots, including slots with no current march.
        internal const int AllColumns=(1<<ColumnCount)-1;
        public int PartialHomeRecall;
        internal int AutoRecallMask()=>AutoHomeRecall?AllColumns:PartialHomeRecall&AllColumns;
        public bool AutoRecall(int slot)=>(uint)slot<ColumnCount&&(AutoRecallMask()&(1<<slot))!=0;

        // Store the opt-out so old companies continue training missing units.
        // This preference follows the column even when automatic recall is off.
        public int ImmediateDispatchMask;
        public bool AutoRefill(int slot)=>(uint)slot<ColumnCount&&(ImmediateDispatchMask&(1<<slot))==0;

        WarColumn Extra(int i)=>i>0&&i<ColumnCount&&Columns!=null&&i<=Columns.Count?Columns[i-1]:null;
        public WarRun RunAt(int i)=>i==0?Run:Extra(i)?.Run;
        public WarRun SuspendedAt(int i)=>i==0?Suspended:Extra(i)?.Suspended;
        public WarRecord SortieAt(int i)=>i==0?Sortie:Extra(i)?.Sortie;

        // A command and each tick operate on just one column. Nested scopes
        // only change lookup context, never move a live run between slots.
        [NonSerialized] internal int CurrentColumn;
        public readonly struct ColumnScope : IDisposable
        {
            readonly WarCompany company;
            readonly int previous;
            internal ColumnScope(WarCompany owner,int index)
            {
                if((uint)index>=ColumnCount)throw new ArgumentOutOfRangeException(nameof(index));
                company=owner;previous=owner.CurrentColumn;owner.CurrentColumn=index;
            }
            public void Dispose()=>company.CurrentColumn=previous;
        }
        public ColumnScope UseColumn(int index)=>new(this,index);
        WarColumn Writable()
        {
            Columns??=new();
            while(Columns.Count<CurrentColumn)Columns.Add(new WarColumn());
            return Columns[CurrentColumn-1];
        }
        internal WarRun ActiveRun
        {
            get=>RunAt(CurrentColumn);
            set{if(CurrentColumn==0)Run=value;else Writable().Run=value;}
        }
        internal WarRecord ActiveSortie
        {
            get=>SortieAt(CurrentColumn);
            set{if(CurrentColumn==0)Sortie=value;else Writable().Sortie=value;}
        }
        internal WarRun PausedRun
        {
            get=>SuspendedAt(CurrentColumn);
            set{if(CurrentColumn==0)Suspended=value;else Writable().Suspended=value;}
        }
        internal WarRun FirstRun()
        {
            for(int i=0;i<ColumnCount;i++)
                if(RunAt(i) is {Phase:<4} r)return r;
            return Run??RunAt(1)??RunAt(2);
        }
        internal int RaidingColumn(int target)
        {
            for(int i=0;i<ColumnCount;i++)
                if(RunAt(i) is {Mission:13,Phase:2,AidStart:0,ContactWith:0,JoinedAssault:false} r&&r.Target==target)return i;
            return 0;
        }
        internal bool InContact()
        {
            for(int i=0;i<ColumnCount;i++)if(RunAt(i)?.ContactWith>0)return true;
            return false;
        }

        // Unity's inline JSON serialization replaces null classes with empty
        // instances. Preserve presence per slot, including holes in the list.
        internal void PrepareColumns()
        {
            if(Columns==null)return;
            foreach(var slot in Columns)
            {
                slot.HasRun=slot.Run!=null;
                slot.HasBattle=slot.Run?.Battle!=null;
            }
        }
        internal void RestoreColumns()
        {
            Columns??=new();
            for(int i=0;i<=Columns.Count&&i<ColumnCount;i++)
            {
                using var scope=UseColumn(i);
                if(i>0)
                {
                    var slot=Extra(i);
                    if(!slot.HasRun)slot.Run=null;
                    else if(!slot.HasBattle)slot.Run.Battle=null;
                }
                if(ActiveRun?.AidDetour!=true)PausedRun=null;
                else if(PausedRun!=null)PausedRun.Battle=null;
                if(ActiveSortie?.Start==0)ActiveSortie=null;
            }
        }
    }
}
