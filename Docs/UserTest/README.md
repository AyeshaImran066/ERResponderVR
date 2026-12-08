# Running the classmate user test (5–8 participants)

1. **Print** `UserTestSheet.md`, one copy per participant. It's anonymous: participant codes only.
2. **Before each run**, set the participant code in `ER_Persistent` → **Systems → SessionData → Session Log Writer → Participant Code**. In the Windows build, the code is `anon`; write the time on the sheet so you can match the rows.
3. **During the run**, the facilitator fills in the task table and observations. The participant fills in the questionnaire afterwards.
4. **Logs:** every finished session is saved automatically:
   - One JSON file per session with the full record: triage tags, pupil checks, steps with times, wrong-step messages.
   - One row per session in `sessions.csv`: times, triage accuracy, wrong steps.

   They're saved in `%USERPROFILE%\AppData\LocalLow\NUST CS-365 Group\ER Responder VR\SessionLogs\`. The Console prints the exact path.
5. **Afterwards**, copy each sheet into `ResultsTemplate.csv`, one row per participant.
6. **Report table:** mean and range for total time, triage accuracy, errors and hints, plus the mean presence, usability and comfort scores. Add a short discussion of the most common problems from the observations.
