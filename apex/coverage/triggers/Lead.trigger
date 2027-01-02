trigger Lead on Lead (before insert) {
    for (Lead l : Trigger.new) {
        if (l.LastName == 'wide3') l.Company = 'renamed';
    }
}
