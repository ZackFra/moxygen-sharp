@IsTest
private class CoverageApprovalProcessTest {
    static CoverageApproval__c record(String kind, Decimal amount) {
        CoverageApproval__c rec = new CoverageApproval__c(Name = 'Rec', Kind__c = kind, Amount__c = amount, Stage__c = 'Draft', Note__c = 'note');
        insert rec;
        return rec;
    }

    static CoverageApproval__c load(Id recId) {
        return [SELECT Id, Stage__c, Note__c, Score__c, Flag__c, Due__c, Approver__c FROM CoverageApproval__c WHERE Id = :recId];
    }

    static User approver() {
        User u = new User(FirstName = 'Ann', LastName = 'Approver', Alias = 'aapp', Email = 'approver@example.com',
            Username = 'approver@example.com', TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US',
            EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        insert u;
        return u;
    }

    static Approval.ProcessSubmitRequest submitRequest(Id recId) {
        Approval.ProcessSubmitRequest req = new Approval.ProcessSubmitRequest();
        req.setObjectId(recId);
        req.setComments('please');
        return req;
    }

    static Approval.ProcessWorkitemRequest action(Id workitemId, String name) {
        Approval.ProcessWorkitemRequest req = new Approval.ProcessWorkitemRequest();
        req.setWorkitemId(workitemId);
        req.setAction(name);
        req.setComments(name + ' comment');
        return req;
    }

    static String failure(Approval.ProcessRequest req) {
        Approval.ProcessResult result = Approval.process(req, false);
        Assert.isFalse(result.isSuccess(), 'expected failure');
        return result.getErrors()[0].getStatusCode();
    }

    @IsTest
    static void definitionsAreQueryable() {
        ProcessDefinition def = [SELECT Id, Name, DeveloperName, Type, State, TableEnumOrId, (SELECT Id, DeveloperName FROM Nodes) FROM ProcessDefinition WHERE DeveloperName = 'Multi'];
        Assert.areEqual('Multi Label', def.Name);
        Assert.areEqual('Approval', def.Type);
        Assert.areEqual('Active', def.State);
        Assert.areEqual('CoverageApproval__c', def.TableEnumOrId);
        Assert.areEqual(2, def.Nodes.size());
        ProcessDefinition inactive = [SELECT State FROM ProcessDefinition WHERE DeveloperName = 'Inactive'];
        Assert.areEqual('Inactive', inactive.State);
    }

    @IsTest
    static void multiStepApproval() {
        User other = approver();
        CoverageApproval__c rec = record('multi', 200);
        Approval.ProcessResult submitted = Approval.process(submitRequest(rec.Id));
        Assert.isTrue(submitted.isSuccess());
        Assert.areEqual('Pending', submitted.getInstanceStatus());
        Assert.areEqual(rec.Id, submitted.getEntityId());
        Assert.areEqual(0, submitted.getErrors().size());
        Assert.areEqual(UserInfo.getUserId(), submitted.getActorIds()[0]);
        Assert.isTrue(Approval.isLocked(rec.Id));
        CoverageApproval__c stored = load(rec.Id);
        Assert.areEqual('Submitted', stored.Stage__c);
        Assert.isNull(stored.Note__c);

        Id instanceId = submitted.getInstanceId();
        ProcessInstance inst = [SELECT Id, Status, TargetObjectId, SubmittedById, ProcessDefinition.DeveloperName, (SELECT Id, StepStatus, Comments FROM Steps), (SELECT Id FROM Workitems) FROM ProcessInstance WHERE Id = :instanceId];
        Assert.areEqual('Pending', inst.Status);
        Assert.areEqual(rec.Id, inst.TargetObjectId);
        Assert.areEqual(UserInfo.getUserId(), inst.SubmittedById);
        Assert.areEqual('Multi', inst.ProcessDefinition.DeveloperName);
        Assert.areEqual('Started', inst.Steps[0].StepStatus);
        Assert.areEqual('please', inst.Steps[0].Comments);
        Assert.areEqual(submitted.getNewWorkitemIds()[0], inst.Workitems[0].Id);

        ProcessInstanceWorkitem item = [SELECT Id, ActorId, OriginalActorId, ProcessInstance.TargetObjectId FROM ProcessInstanceWorkitem WHERE ProcessInstance.TargetObjectId = :rec.Id];
        Assert.areEqual(UserInfo.getUserId(), item.ActorId);
        Assert.areEqual(rec.Id, item.ProcessInstance.TargetObjectId);

        Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, failure(action(item.Id, 'Approve')));
        Assert.areEqual('Submitted', load(rec.Id).Stage__c, 'failed step rolled back');

        Approval.ProcessWorkitemRequest first = action(item.Id, 'Approve');
        first.setNextApproverIds(new Id[] { other.Id });
        Approval.ProcessResult advanced = Approval.process(first);
        Assert.areEqual('Pending', advanced.getInstanceStatus());
        Assert.areEqual(other.Id, advanced.getActorIds()[0]);
        stored = load(rec.Id);
        Assert.areEqual('Reviewed', stored.Stage__c);
        Assert.areEqual(400, stored.Score__c);

        Approval.ProcessResult done = Approval.process(action(advanced.getNewWorkitemIds()[0], 'Approve'));
        Assert.areEqual('Approved', done.getInstanceStatus());
        Assert.areEqual(0, done.getNewWorkitemIds().size());
        Assert.isTrue(Approval.isLocked(rec.Id), 'final approval lock');
        stored = load(rec.Id);
        Assert.areEqual('Approved', stored.Stage__c);
        Assert.areEqual(true, stored.Flag__c);
        Assert.areEqual(Date.newInstance(2030, 1, 15), stored.Due__c);

        inst = [SELECT Status, CompletedDate, LastActorId FROM ProcessInstance WHERE Id = :instanceId];
        Assert.areEqual('Approved', inst.Status);
        Assert.isNotNull(inst.CompletedDate);
        Assert.areEqual(UserInfo.getUserId(), inst.LastActorId);
        List<ProcessInstanceStep> steps = [SELECT Comments, StepNode.DeveloperName FROM ProcessInstanceStep WHERE ProcessInstanceId = :instanceId AND StepStatus = 'Approved'];
        Assert.areEqual(2, steps.size());
        Assert.areEqual('Approve comment', steps[0].Comments);
        Assert.areEqual(0, [SELECT COUNT() FROM ProcessInstanceWorkitem]);
    }

    @IsTest
    static void historyAndChildRelationships() {
        CoverageApproval__c rec = record('multi', 200);
        Approval.ProcessResult submitted = Approval.process(submitRequest(rec.Id));
        CoverageApproval__c parent = [SELECT Id, (SELECT Id, Status FROM ProcessInstances), (SELECT Id, StepStatus, IsPending FROM ProcessSteps) FROM CoverageApproval__c WHERE Id = :rec.Id];
        Assert.areEqual(submitted.getInstanceId(), parent.ProcessInstances[0].Id);
        Assert.areEqual(2, parent.ProcessSteps.size());

        ProcessInstance inst = [SELECT Id, (SELECT Id, StepStatus, IsPending, ProcessNode.Name FROM StepsAndWorkitems WHERE IsPending = true) FROM ProcessInstance WHERE Id = :submitted.getInstanceId()];
        Assert.areEqual(1, inst.StepsAndWorkitems.size());
        Assert.areEqual('Pending', inst.StepsAndWorkitems[0].StepStatus);
        Assert.areEqual('First Label', inst.StepsAndWorkitems[0].ProcessNode.Name);

        List<ProcessInstanceHistory> history = [SELECT Id, TargetObjectId FROM ProcessInstanceHistory WHERE TargetObjectId = :rec.Id];
        Assert.areEqual(2, history.size());

        Account account = new Account(Name = 'Clone');
        insert account;
        Approval.process(submitRequest(account.Id));
        Account loaded = [SELECT Id, (SELECT Id FROM ProcessInstances), (SELECT Id FROM ProcessSteps) FROM Account WHERE Id = :account.Id];
        Assert.areEqual(1, loaded.ProcessInstances.size());
        Assert.areEqual(2, loaded.ProcessSteps.size());
    }

    @IsTest
    static void rejectAndRecall() {
        CoverageApproval__c rec = record('multi', 200);
        Approval.ProcessResult submitted = Approval.process(submitRequest(rec.Id));
        Approval.ProcessResult rejected = Approval.process(action(submitted.getNewWorkitemIds()[0], 'Reject'));
        Assert.areEqual('Rejected', rejected.getInstanceStatus());
        Assert.isFalse(Approval.isLocked(rec.Id));
        Assert.areEqual('Rejected', load(rec.Id).Stage__c);

        submitted = Approval.process(submitRequest(rec.Id));
        Approval.ProcessResult removed = Approval.process(action(submitted.getNewWorkitemIds()[0], 'Removed'));
        Assert.areEqual('Removed', removed.getInstanceStatus());
        Assert.isFalse(Approval.isLocked(rec.Id));
        Assert.areEqual('Recalled', load(rec.Id).Stage__c);
        Assert.areEqual(1, [SELECT COUNT() FROM ProcessInstanceStep WHERE StepStatus = 'Removed']);
    }

    @IsTest
    static void formulaCriteriaAndRelatedApprover() {
        User other = approver();
        CoverageApproval__c low = record('formula', 10);
        Assert.areEqual(StatusCode.NO_APPLICABLE_PROCESS, failure(submitRequest(low.Id)));

        CoverageApproval__c rec = record('formula', 100);
        Assert.areEqual(StatusCode.MANAGER_NOT_DEFINED, failure(submitRequest(rec.Id)));
        rec.Approver__c = other.Id;
        update rec;
        Approval.ProcessResult submitted = Approval.process(submitRequest(rec.Id));
        Assert.areEqual(other.Id, submitted.getActorIds()[0]);
        Approval.process(action(submitted.getNewWorkitemIds()[0], 'Reject'));
        Assert.isTrue(Approval.isLocked(rec.Id), 'final rejection lock');
    }

    @IsTest
    static void namedProcessAndSkipCriteria() {
        User other = approver();
        CoverageApproval__c rec = record('none', 1);
        Approval.ProcessSubmitRequest req = submitRequest(rec.Id);
        req.setSkipEntryCriteria(true);
        Assert.areEqual(StatusCode.NO_APPLICABLE_PROCESS, failure(req), 'skip needs a named process');

        req.setProcessDefinitionNameOrId('Named');
        req.setSkipEntryCriteria(false);
        Assert.areEqual(StatusCode.NO_APPLICABLE_PROCESS, failure(req));

        ProcessDefinition def = [SELECT Id FROM ProcessDefinition WHERE DeveloperName = 'Named'];
        req.setProcessDefinitionNameOrId(def.Id);
        req.setSkipEntryCriteria(true);
        req.setSubmitterId(other.Id);
        req.setNextApproverIds(new List<Id>{ other.Id });
        Assert.isTrue(req.getSkipEntryCriteria());
        Approval.ProcessResult submitted = Approval.process(req);
        ProcessInstance inst = [SELECT SubmittedById FROM ProcessInstance WHERE Id = :submitted.getInstanceId()];
        Assert.areEqual(other.Id, inst.SubmittedById);
        CoverageApproval__c stored = load(rec.Id);
        Assert.areEqual(other.Id, stored.Approver__c);
        Assert.areEqual('Submitted', stored.Stage__c);
    }

    @IsTest
    static void errorsUseStatusCodes() {
        CoverageApproval__c rec = record('multi', 200);
        Approval.ProcessResult submitted = Approval.process(submitRequest(rec.Id));
        Assert.areEqual(StatusCode.ALREADY_IN_PROCESS, failure(submitRequest(rec.Id)));
        try {
            Approval.process(submitRequest(rec.Id));
            Assert.fail('expected exception');
        } catch (DmlException e) {
            Assert.areEqual(StatusCode.ALREADY_IN_PROCESS, e.getDmlType(0));
            Assert.isTrue(e.getMessage().startsWith('Process failed. First exception on row 0; first error: ALREADY_IN_PROCESS'));
        }

        Account account = new Account(Name = 'Nothing');
        insert account;
        Assert.areEqual(StatusCode.NO_APPLICABLE_PROCESS, failure(submitRequest(account.Id)));

        Id item = submitted.getNewWorkitemIds()[0];
        Assert.areEqual(StatusCode.INVALID_OPERATION, failure(action(item, 'Bogus')));
        Approval.process(action(item, 'Reject'));
        Assert.areEqual(StatusCode.INVALID_CROSS_REFERENCE_KEY, failure(action(item, 'Reject')));

        CoverageApproval__c broken = record('broken', 1);
        Assert.areEqual(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, failure(submitRequest(broken.Id)));
        Assert.isFalse(Approval.isLocked(broken.Id));
        Assert.areEqual(0, [SELECT COUNT() FROM ProcessInstance WHERE TargetObjectId = :broken.Id]);
    }

    @IsTest
    static void bulkAllOrNone() {
        CoverageApproval__c good = record('multi', 200);
        CoverageApproval__c bad = record('multi', 5);
        List<Approval.ProcessSubmitRequest> requests = new List<Approval.ProcessSubmitRequest>{ submitRequest(good.Id), submitRequest(bad.Id) };
        try {
            Approval.process(requests);
            Assert.fail('expected exception');
        } catch (DmlException e) {
            Assert.areEqual(1, e.getDmlIndex(0));
        }
        Assert.areEqual(0, [SELECT COUNT() FROM ProcessInstance]);
        Assert.isFalse(Approval.isLocked(good.Id));
        Assert.areEqual('Draft', load(good.Id).Stage__c);

        List<Approval.ProcessResult> results = Approval.process(requests, false);
        Assert.isTrue(results[0].isSuccess());
        Assert.isFalse(results[1].isSuccess());

        List<Approval.ProcessWorkitemRequest> actions = new List<Approval.ProcessWorkitemRequest>{ action(results[0].getNewWorkitemIds()[0], 'Reject') };
        Assert.areEqual('Rejected', Approval.process(actions)[0].getInstanceStatus());
    }

    @IsTest
    static void stepCriteriaAndUnanimous() {
        approver();
        CoverageApproval__c rec = record('filter', 500);
        Approval.ProcessResult submitted = Approval.process(submitRequest(rec.Id));
        Assert.areEqual(2, submitted.getNewWorkitemIds().size());
        ProcessInstanceHistory pending = [SELECT ProcessNode.DeveloperName FROM ProcessInstanceHistory WHERE IsPending = true LIMIT 1];
        Assert.areEqual('Both', pending.ProcessNode.DeveloperName);
        Assert.areEqual('Pending', Approval.process(action(submitted.getNewWorkitemIds()[0], 'Approve')).getInstanceStatus());
        Assert.areEqual('Approved', Approval.process(action(submitted.getNewWorkitemIds()[1], 'Approve')).getInstanceStatus());
        Assert.isFalse(Approval.isLocked(rec.Id));

        CoverageApproval__c auto = record('auto', 1);
        Assert.areEqual('Approved', Approval.process(submitRequest(auto.Id)).getInstanceStatus());
        Assert.areEqual('Approved', load(auto.Id).Stage__c);
    }

    @IsTest
    static void hierarchyAndBackToPrevious() {
        User manager = approver();
        User me = [SELECT Id FROM User WHERE Id = :UserInfo.getUserId()];
        me.ManagerId = manager.Id;
        update me;
        CoverageApproval__c rec = record('back', 1);
        Approval.ProcessResult submitted = Approval.process(submitRequest(rec.Id));
        Approval.ProcessResult advanced = Approval.process(action(submitted.getNewWorkitemIds()[0], 'Approve'));
        Assert.areEqual(manager.Id, advanced.getActorIds()[0]);
        Assert.areEqual(1, [SELECT COUNT() FROM ProcessInstanceStep WHERE StepStatus = 'NoResponse']);
        Approval.ProcessResult back = Approval.process(action(advanced.getNewWorkitemIds()[0], 'Reject'));
        Assert.areEqual('Pending', back.getInstanceStatus());
        Assert.areEqual(2, back.getNewWorkitemIds().size());
    }

    @IsTest
    static void savepointRestoresApprovalState() {
        CoverageApproval__c rec = record('multi', 200);
        Savepoint before = Database.setSavepoint();
        Approval.ProcessResult submitted = Approval.process(submitRequest(rec.Id));
        Savepoint pending = Database.setSavepoint();
        Id item = submitted.getNewWorkitemIds()[0];
        Approval.process(action(item, 'Reject'));
        Database.rollback(pending);
        Assert.isTrue(Approval.isLocked(rec.Id));
        Assert.areEqual('Pending', [SELECT Status FROM ProcessInstance].Status);
        Assert.areEqual('Submitted', load(rec.Id).Stage__c);
        Assert.areEqual('Rejected', Approval.process(action(item, 'Reject')).getInstanceStatus());

        Database.rollback(before);
        Assert.areEqual(0, [SELECT COUNT() FROM ProcessInstance]);
        Assert.isFalse(Approval.isLocked(rec.Id));
        Assert.areEqual(1, [SELECT COUNT() FROM ProcessDefinition WHERE DeveloperName = 'Multi']);
        Assert.isTrue(Approval.process(submitRequest(rec.Id)).isSuccess());
    }
}
