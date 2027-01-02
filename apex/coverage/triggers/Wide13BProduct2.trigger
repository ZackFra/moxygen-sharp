trigger Wide13BProduct2 on Product2 (before insert, after insert, before update, after update, before delete, after delete) {
    Wide13BLog.run();
}
