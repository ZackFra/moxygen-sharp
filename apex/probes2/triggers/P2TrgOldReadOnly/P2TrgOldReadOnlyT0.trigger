trigger P2TrgOldReadOnlyT0 on Account (before update) {
    Account prior = Trigger.old[0];
    try { prior.Description = 'x'; } catch (Exception e) { Trk.text = e.getTypeName(); }
}
