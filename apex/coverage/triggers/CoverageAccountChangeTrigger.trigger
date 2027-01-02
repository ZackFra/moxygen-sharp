trigger CoverageAccountChangeTrigger on AccountChangeEvent (after insert) {
    for (AccountChangeEvent e : Trigger.new) {
        CoverageChangeLog.headers.add(e.ChangeEventHeader);
        CoverageChangeLog.values.add(e.Industry);
    }
}
