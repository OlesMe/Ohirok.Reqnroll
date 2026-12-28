Feature: Leftovers with the default settings
  autoPerformOnStart is on unless a project turns it off.

  Scenario: The leftovers of the previous run are deleted before the first scenario
    Then the leftover was deleted before the hooks of the project
