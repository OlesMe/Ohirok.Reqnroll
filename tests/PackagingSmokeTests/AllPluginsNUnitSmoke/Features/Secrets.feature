Feature: Secrets next to the other plugins

  Scenario: A registered value is not in the output of the runner
    Given a user signs in with "smoke-secret-value"
    Then the output of the test has stars in place of the value
