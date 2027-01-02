trigger Lead on Lead (before insert) {
    for (Lead l : Trigger.new) {
        if (l.LastName == 'wide4b') l.Company = String.valueOf(l.OwnerId);
        if (l.LastName == 'wide3') l.Company = 'renamed';
    }
    if (Trigger.new[0].LastName == 'wide9c') Trigger.new.get(0).company = Trigger.new.get(0).email;
}
