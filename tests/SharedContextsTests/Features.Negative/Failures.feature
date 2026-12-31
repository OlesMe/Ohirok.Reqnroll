Feature: Failures of what is shared

  @broken
  Rule: The hook of the rule fails

    Scenario: FAIL A scenario of a rule whose hook failed
      Then nothing is wrong

    Scenario: FAIL Another scenario of a rule whose hook failed
      Then nothing is wrong

  Rule: The shared Background fails

    # #once
    Background:
      Given the first step passes
      And the second step fails
      And the third step is not reached

    Scenario: FAIL A scenario after a failed shared Background
      Then nothing is wrong

    Scenario: FAIL Another scenario after a failed shared Background
      Then nothing is wrong
