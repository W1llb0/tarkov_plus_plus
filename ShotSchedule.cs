// One outstanding capture at most. Time is monotonic, no catch-up bursts.
sealed class ShotSchedule {
    public enum Step {Wait,Capture,Timeout}
    public bool Running{get;private set;}
    public bool Pending{get;private set;}
    long due,deadline;
    public bool Due(long now)=>Running&&!Pending&&now>=due;
    public void Start(long now,int seconds){
        Running=true;Pending=false;due=now+seconds*1000L;
    }
    public void Stop(){Running=false;Pending=false;}
    public void Received(){Pending=false;}
    public Step Tick(long now,int seconds,bool ready,bool busy){
        if(!Running)return Step.Wait;
        if(Pending){
            if(now<deadline)return Step.Wait;
            Stop();return Step.Timeout;
        }
        if(!ready){due=Math.Max(due,now+300);return Step.Wait;}
        if(busy||now<due)return Step.Wait;
        Pending=true;deadline=now+6000;due=now+seconds*1000L;
        return Step.Capture;
    }
}
