(() => {
    const form = document.getElementById("githubIssueLookupForm");
    if (!form) return;

    const input = document.getElementById("githubIssueUrl");
    const button = document.getElementById("githubIssueLookupButton");
    const message = document.getElementById("githubIssueMessage");
    const result = document.getElementById("githubIssueResult");

    form.addEventListener("submit", async (event) => {
        event.preventDefault();
        result.hidden = true;
        message.textContent = "Loading issue details…";
        button.disabled = true;

        try {
            const response = await fetch("/GitHub/Lookup?issueUrl=" + encodeURIComponent(input.value.trim()), {
                headers: { "Accept": "application/json" }
            });
            const data = await response.json();
            if (!response.ok) throw new Error(data.message || "Could not load this issue.");

            document.getElementById("githubIssueTitle").textContent = "#" + data.number + ": " + data.title;
            document.getElementById("githubIssueRepository").textContent = data.repository;
            document.getElementById("githubIssueState").textContent = data.state;
            document.getElementById("githubIssueAuthor").textContent = data.author;
            document.getElementById("githubIssueLabels").textContent = data.labels.length ? data.labels.join(", ") : "None";
            const updated = document.getElementById("githubIssueUpdated");
            updated.dateTime = data.updatedAt;
            updated.textContent = new Date(data.updatedAt).toLocaleString();
            const link = document.getElementById("githubIssueLink");
            link.href = data.htmlUrl;
            result.hidden = false;
            message.textContent = "Issue details loaded from GitHub.";
        } catch (error) {
            message.textContent = error instanceof Error ? error.message : "Could not load this issue.";
        } finally {
            button.disabled = false;
        }
    });
})();
