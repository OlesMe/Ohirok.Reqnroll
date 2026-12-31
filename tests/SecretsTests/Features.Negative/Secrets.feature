Feature: Secrets do not get into the results

  Scenario: FAIL A secret in an error
    Given a user signs in with the password 'Kav&un 7%"x'
    Then the sign-in fails with the password in the error

  Scenario: FAIL A long secret that the trace shortens
    Given a user signs in with a long token "tok-0123456789abcdefghijklmnopqrstuvwxyz0123456789abcdefghijklmnopqrstuvwxyz0123456789abcdefghijklmnopqrstuvwxyz0123456789"
    Then the sign-in fails

  Scenario: FAIL A secret in the output
    Given the output has the password as it is, in JSON, in a URL and in HTML
    Then the sign-in fails

  Scenario: FAIL A secret in a table and a text file
    Given the settings:
      | name     | value          |
      | password | Kav&un 7%"x   |
    And a log with the password is attached
    Then the sign-in fails
