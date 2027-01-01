@RestResource(urlMapping='/svc/*')
global class Svc {
    @HttpPut global static Id put(String name) { Account a = new Account(Name = name); insert a; return a.Id; }
    @HttpPatch global static void patch(Id i) { update new Account(Id = i, Description = 'patched'); }
    @HttpDelete global static void del() { delete [SELECT Id FROM Account WHERE Id = :RestContext.request.requestURI.substringAfterLast('/')]; }
}
