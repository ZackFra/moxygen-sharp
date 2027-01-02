trigger Wide22DContact on Contact (before insert, before update, before delete, after insert, after update, after delete, after undelete) {
    Wide22DLog.run('C');
}
