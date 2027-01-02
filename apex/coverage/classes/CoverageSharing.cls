public with sharing class CoverageSharing {
    public static Integer count() { return [SELECT COUNT() FROM CoverageSecret__c]; }
    public static Integer viaInherits() { return new Inherits().count(); }
    public static Integer viaOpen() { return new Open().count(); }
    public static void save(SObject record) { update record; }
    public static void remove(SObject record) { delete record; }

    public inherited sharing class Inherits {
        public Integer count() { return [SELECT Id FROM CoverageSecret__c].size(); }
    }

    public without sharing class Open {
        public Integer count() { return [SELECT COUNT() FROM CoverageSecret__c]; }
        public Integer viaInherits() { return new Inherits().count(); }
        public Integer viaShared() { return CoverageSharing.count(); }
        public Integer userMode() { return [SELECT COUNT() FROM CoverageSecret__c WITH USER_MODE]; }
        public Integer userModeList() { return [SELECT Id FROM CoverageSecret__c WITH USER_MODE].size(); }
        public Integer userModeDynamic() { return Database.query('SELECT Id FROM CoverageSecret__c', AccessLevel.USER_MODE).size(); }
        public Integer userModeAggregate() { return (Integer) [SELECT COUNT(Id) n FROM CoverageSecret__c WITH USER_MODE][0].get('n'); }
        public Boolean userModeLocator() { return Database.getQueryLocator([SELECT Id FROM CoverageSecret__c], AccessLevel.USER_MODE).iterator().hasNext(); }
        public void save(SObject record) { update record; }
        public void saveAsUser(SObject record) { update as user record; }
    }
}
