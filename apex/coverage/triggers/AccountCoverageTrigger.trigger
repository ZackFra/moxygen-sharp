trigger AccountCoverageTrigger on Account (before insert, after insert, before update, after update, before delete, after delete) {
    if (Trigger.operationType == TriggerOperation.BEFORE_INSERT) {
        for (Account record : Trigger.new) {
            if (record.Name == 'Reject') {
                record.addError('Name is rejected');
            } else if (record.Name == 'Need Default Record Type' && record.RecordTypeId == null) {
                record.addError('Default RecordTypeId must be assigned before insert');
            } else if (String.isBlank(record.Name)) {
                record.Name = 'Unnamed';
            } else if (!record.Name.endsWith(' Triggered')) {
                record.Name = record.Name + ' Triggered';
            }
        }
    }

    if (Trigger.isAfter && Trigger.isInsert) {
        List<Task> tasks = new List<Task>();
        for (Account record : Trigger.new) {
            tasks.add(new Task(Subject = 'Created ' + record.Name, WhatId = record.Id, Status = 'Not Started'));
        }
        insert tasks;
    }

    if (Trigger.isBefore && Trigger.isUpdate) {
        for (Account record : Trigger.new) {
            Account previous = (Account) Trigger.oldMap.get(record.Id);
            if (previous != null && record.Name == previous.Name) {
                record.Description = 'Unchanged';
            }
        }
    }

    if (Trigger.isAfter && Trigger.isDelete) {
        for (Account record : Trigger.old) {
            TrgItemLog.seen.put('master', String.valueOf(record.MasterRecordId));
            insert new Task(Subject = 'Deleted ' + record.Name, Status = 'Completed');
        }
    }
}
