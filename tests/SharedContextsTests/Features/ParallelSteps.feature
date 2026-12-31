Feature: Steps of a shared Background that run at once

  # #once
  Background:
    # #parallel
    Given stock A is filled
    # #parallel
    And stock B is filled

  Scenario Outline: Both are filled once and read by all
    Then stocks A and B were filled once

    Examples:
      | row |
      | 1   |
      | 2   |
      | 3   |
