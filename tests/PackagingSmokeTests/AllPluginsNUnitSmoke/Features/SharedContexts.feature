Feature: Shared contexts from the package

  Rule: The hook runs once

    # #once
    Background:
      Given the stock is counted

    Scenario: The first scenario
      Then the rule was opened and counted once

    Scenario: The second scenario
      Then the rule was opened and counted once
