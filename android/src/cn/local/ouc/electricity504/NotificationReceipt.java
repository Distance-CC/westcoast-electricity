package cn.local.ouc.electricity504;

/** Confirms this specific attempt, not an older notification with the same ID. */
public final class NotificationReceipt {
    public interface Probe {
        void prepare();
        boolean current();
        boolean allowed();
        void post();
        boolean active();
        void pause(long millis) throws InterruptedException;
    }
    public enum Outcome {CONFIRMED,BLOCKED,UNCONFIRMED,CANCELLED,FAILED}
    public static final class Result {
        public final Outcome outcome;public final String message;
        Result(Outcome outcome,String message){this.outcome=outcome;this.message=message;}
        public boolean confirmed(){return outcome==Outcome.CONFIRMED;}
    }
    public static Result deliver(Probe p) {
        try {
            if(!p.current())return new Result(Outcome.CANCELLED,"提醒已取消");
            p.prepare();
            if(!p.allowed())return new Result(Outcome.BLOCKED,"通知权限或通知类别被关闭，请检查通知设置");
            if(!p.current())return new Result(Outcome.CANCELLED,"提醒已取消");
            p.post();
            // Posting is asynchronous. Poll only on a worker thread, with a fixed
            // bound; an immediate absent notification is not a delivery failure.
            for(int i=0;i<=10;i++) {
                if(!p.current())return new Result(Outcome.CANCELLED,"提醒设置已改变，本次已取消");
                if(!p.allowed())return new Result(Outcome.BLOCKED,"发送时通知权限被关闭，未开始重复提醒计时");
                if(p.active())return new Result(Outcome.CONFIRMED,"已确认进入通知栏；横幅和声音由系统设置控制");
                if(i<10)p.pause(100);
            }
            return new Result(Outcome.UNCONFIRMED,"尚未确认进入通知栏，后续查询将重试");
        }catch(InterruptedException e){Thread.currentThread().interrupt();return new Result(Outcome.CANCELLED,"后台检查被中断，未开始重复提醒计时");}
        catch(RuntimeException e){return new Result(Outcome.FAILED,"通知发送失败（"+e.getClass().getSimpleName()+"），后续查询将重试");}
    }
}
