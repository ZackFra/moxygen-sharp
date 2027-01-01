public class S implements Schedulable { public void execute(SchedulableContext sc) { if (System.isScheduled()) Trk.add(String.valueOf(sc.getTriggerId())); } }
