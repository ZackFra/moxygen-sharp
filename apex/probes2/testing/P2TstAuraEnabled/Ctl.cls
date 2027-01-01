public with sharing class Ctl { @AuraEnabled(cacheable=true) public static String get() { return 'ok'; } }
