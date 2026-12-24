[/browser](slashCommand;browser) 

Act as a professional QA tester. I want you to perform REAL END-TO-END WORKFLOW TESTING of my application using your browser agent.

Do not just inspect my source code or create test cases. Actually operate the application in the browser like a real human user.

TESTING INSTRUCTIONS:

    Start my application and open it in your browser.
    Explore the entire application and identify all available user roles.
    Identify every complete workflow and user journey.
    Start from the first step of each workflow and execute every step in sequence.
    Click buttons, navigate pages, enter data, submit forms, and verify the results.
    Test navigation between different modules and pages.
    Verify that data entered in one step correctly appears in the next step.
    Test successful workflows as well as invalid inputs and failure scenarios.
    Test role-based permissions and access restrictions.
    Verify that backend APIs and database operations work correctly through the application's UI.

IMPORTANT TESTING RULES:

    Act like a real end user.
    Do not skip intermediate steps.
    Do not assume a workflow works just because the UI looks correct.
    Verify the actual result after every important action.
    Capture screenshots at important workflow stages.
    Check browser console errors and failed network requests.
    Do not use fake success messages as proof of functionality.
    Do not delete production data or perform destructive operations.
    Ask me for test credentials if authentication is required.

BUG HANDLING:

If a workflow fails:

    Identify the exact step where it fails.
    Investigate the root cause.
    Report the issue.
    Fix it only after identifying the cause.
    Repeat the entire failed workflow to verify the fix.

FINAL REPORT:

Create a workflow testing report with:

    Workflow name
    Steps executed
    Expected result
    Actual result
    PASS / FAIL status
    Screenshots or evidence
    Bugs discovered
    Bugs fixed
    Remaining issues

Start by exploring the application and discovering all workflows. Then test each workflow from beginning to end.

Do not stop after testing the homepage or dashboard. Test the complete application.