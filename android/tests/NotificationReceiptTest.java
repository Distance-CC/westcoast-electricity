import cn.local.ouc.electricity504.NotificationReceipt;

public final class NotificationReceiptTest {
    static int passed;
    static void check(boolean ok,String name){if(!ok)throw new AssertionError(name);passed++;System.out.println("PASS: "+name);}
    static class Probe implements NotificationReceipt.Probe {
        int posts,pauses,visibleAfter;boolean enabled=true,valid=true,channel,oldOnly,throwPost,revokeAfterPost,cancelAfterPause,interrupt;
        public void prepare(){channel=true;}
        public boolean current(){return valid;}
        public boolean allowed(){return enabled&&channel;}
        public void post(){posts++;if(throwPost)throw new SecurityException("denied");if(revokeAfterPost)enabled=false;}
        public boolean active(){return posts>0&&pauses>=visibleAfter&&!oldOnly;}
        public void pause(long millis)throws InterruptedException{pauses++;if(interrupt)throw new InterruptedException();if(cancelAfterPause)valid=false;}
    }
    public static void main(String[] args){
        Probe p=new Probe();
        check(NotificationReceipt.deliver(p).confirmed()&&p.channel&&p.posts==1,"channel prepared before confirmed send");
        p=new Probe();p.visibleAfter=3;
        check(NotificationReceipt.deliver(p).confirmed()&&p.pauses==3&&p.posts==1,"asynchronous posting waits without resending");
        p=new Probe();p.visibleAfter=10;
        check(NotificationReceipt.deliver(p).confirmed()&&p.pauses==10,"last confirmation window accepted");
        p=new Probe();p.visibleAfter=11;
        check(NotificationReceipt.deliver(p).outcome==NotificationReceipt.Outcome.UNCONFIRMED&&p.pauses==10,"unconfirmed posting has bounded wait and no success");
        p=new Probe();p.oldOnly=true;
        check(!NotificationReceipt.deliver(p).confirmed(),"old notification does not confirm new attempt");
        p=new Probe();p.enabled=false;
        check(NotificationReceipt.deliver(p).outcome==NotificationReceipt.Outcome.BLOCKED&&p.posts==0,"disabled notification permission prevents posting");
        p=new Probe();p.revokeAfterPost=true;
        check(NotificationReceipt.deliver(p).outcome==NotificationReceipt.Outcome.BLOCKED,"permission revoked during send does not count as success");
        p=new Probe();p.throwPost=true;
        check(NotificationReceipt.deliver(p).outcome==NotificationReceipt.Outcome.FAILED,"notification exception is reported");
        p=new Probe();p.valid=false;
        check(NotificationReceipt.deliver(p).outcome==NotificationReceipt.Outcome.CANCELLED&&p.posts==0,"cancelled job never posts");
        p=new Probe();p.visibleAfter=3;p.cancelAfterPause=true;
        check(NotificationReceipt.deliver(p).outcome==NotificationReceipt.Outcome.CANCELLED,"settings change or job stop cancels pending confirmation");
        p=new Probe();p.visibleAfter=3;p.interrupt=true;
        check(NotificationReceipt.deliver(p).outcome==NotificationReceipt.Outcome.CANCELLED&&Thread.currentThread().isInterrupted(),"interrupted worker preserves cancellation");
        Thread.interrupted();
        Probe failure=new Probe(){public void prepare(){throw new IllegalStateException();}};
        check(NotificationReceipt.deliver(failure).outcome==NotificationReceipt.Outcome.FAILED&&failure.posts==0,"channel failure cannot be recorded as delivered");
        System.out.println("Total: "+passed+" passed");
    }
}
