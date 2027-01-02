trigger Wide4CItemTrigger on Wide4CItem__c (before update) {
    for (Wide4CItem__c row : Trigger.new) {
        if (row.Name == 'reject') row.addError('rejected');
    }
}
