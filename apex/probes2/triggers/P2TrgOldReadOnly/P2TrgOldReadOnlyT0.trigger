trigger P2TrgOldReadOnlyT0 on Account (before update) {
    try { Trigger.old[0].Description = 'x'; } catch (Exception e) { Trk.text = e.getTypeName(); }
}
